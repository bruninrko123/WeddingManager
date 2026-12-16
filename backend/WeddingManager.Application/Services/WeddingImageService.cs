using Microsoft.Extensions.Logging;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;
using WeddingManager.Domain.Security;

namespace WeddingManager.Application.Services;

/// <summary>
/// Manages S3-backed wedding gallery photos with per-image authorization and compensating storage cleanup.
/// </summary>
public class WeddingImageService
{
    private const long MaxImageBytes = 10 * 1024 * 1024;
    private const int MaxCaptionLength = 300;

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp",
        "image/gif"
    };

    private readonly IWeddingImageRepository _imageRepository;
    private readonly IWeddingRepository _weddingRepository;
    private readonly IWeddingUserRepository _weddingUserRepository;
    private readonly IUserRepository _userRepository;
    private readonly IFileStorage _fileStorage;
    private readonly ILogger<WeddingImageService> _logger;

    public WeddingImageService(
        IWeddingImageRepository imageRepository,
        IWeddingRepository weddingRepository,
        IWeddingUserRepository weddingUserRepository,
        IUserRepository userRepository,
        IFileStorage fileStorage,
        ILogger<WeddingImageService> logger)
    {
        _imageRepository = imageRepository;
        _weddingRepository = weddingRepository;
        _weddingUserRepository = weddingUserRepository;
        _userRepository = userRepository;
        _fileStorage = fileStorage;
        _logger = logger;
    }

    public async Task<IEnumerable<WeddingImageResponseDto>> GetImagesAsync(
        Guid weddingId,
        WeddingImageCategory? category = null)
    {
        var images = await _imageRepository.GetByWeddingIdAsync(weddingId, category);
        return images.Select(MapToDto);
    }

    public async Task<StoredFile> GetImageContentAsync(Guid weddingId, Guid imageId)
    {
        var image = await _imageRepository.GetByIdAsync(imageId, weddingId)
            ?? throw new KeyNotFoundException("Photo not found.");

        return await _fileStorage.DownloadAsync(image.StorageKey);
    }

    public async Task<WeddingImageResponseDto> UploadImageAsync(
        Guid weddingId,
        Guid actorUserId,
        Stream content,
        string fileName,
        string contentType,
        long length,
        WeddingImageCategory? category,
        string? caption)
    {
        ValidateImageInput(content, contentType, length);
        var normalizedCaption = NormalizeCaption(caption);

        var wedding = await _weddingRepository.GetByIdAsync(weddingId);
        if (wedding == null)
        {
            throw new KeyNotFoundException("Wedding not found.");
        }

        var uploader = await _userRepository.GetByIdAsync(actorUserId)
            ?? throw new KeyNotFoundException("Uploader account not found.");

        var extension = GetSafeExtension(fileName, contentType);
        var key = $"weddings/{weddingId}/images/{Guid.NewGuid()}{extension}";
        var storageKey = await _fileStorage.UploadAsync(content, key, contentType);

        try
        {
            var resolvedCategory = category.HasValue && Enum.IsDefined(category.Value)
                ? category.Value
                : WeddingImageCategory.Other;

            var entity = new WeddingImage
            {
                Id = Guid.NewGuid(),
                WeddingId = weddingId,
                UploadedByUserId = actorUserId,
                UploadedByUser = uploader,
                FileName = string.IsNullOrWhiteSpace(fileName) ? $"photo{extension}" : Path.GetFileName(fileName),
                StorageKey = storageKey,
                ContentType = contentType,
                Category = resolvedCategory,
                Caption = normalizedCaption,
                UploadedAt = DateTime.UtcNow
            };

            var saved = await _imageRepository.AddAsync(entity);
            return MapToDto(saved);
        }
        catch
        {
            try
            {
                await _fileStorage.DeleteAsync(storageKey);
            }
            catch (Exception cleanupEx)
            {
                _logger.LogError(cleanupEx, "Failed to clean up S3 image {StorageKey} after DB save failure.", storageKey);
            }

            throw;
        }
    }

    public async Task<WeddingImageResponseDto> UpdateImageAsync(
        Guid weddingId,
        Guid imageId,
        Guid actorUserId,
        WeddingImageCategory? category,
        string? caption,
        Stream? replacementFile = null,
        string? replacementFileName = null,
        string? replacementContentType = null,
        long? replacementLength = null)
    {
        var image = await _imageRepository.GetByIdAsync(imageId, weddingId)
            ?? throw new KeyNotFoundException("Photo not found.");

        await EnsureCanModifyImageAsync(weddingId, actorUserId, image);

        if (category.HasValue && Enum.IsDefined(category.Value))
        {
            image.Category = category.Value;
        }

        if (caption != null)
        {
            image.Caption = NormalizeCaption(caption);
        }

        string? oldKeyToDelete = null;
        string? newlyUploadedKey = null;

        if (replacementFile != null)
        {
            var resolvedContentType = replacementContentType ?? "";
            var resolvedLength = replacementLength ?? 0;
            ValidateImageInput(replacementFile, resolvedContentType, resolvedLength);

            var extension = GetSafeExtension(replacementFileName ?? "photo", resolvedContentType);
            var newKey = $"weddings/{weddingId}/images/{Guid.NewGuid()}{extension}";
            newlyUploadedKey = await _fileStorage.UploadAsync(replacementFile, newKey, resolvedContentType);

            oldKeyToDelete = image.StorageKey;
            image.StorageKey = newlyUploadedKey;
            image.ContentType = resolvedContentType;
            image.FileName = string.IsNullOrWhiteSpace(replacementFileName)
                ? $"photo{extension}"
                : Path.GetFileName(replacementFileName);
        }

        try
        {
            await _imageRepository.UpdateAsync(image);
        }
        catch
        {
            if (!string.IsNullOrEmpty(newlyUploadedKey))
            {
                try
                {
                    await _fileStorage.DeleteAsync(newlyUploadedKey);
                }
                catch (Exception cleanupEx)
                {
                    _logger.LogError(cleanupEx, "Failed to roll back replacement S3 image {StorageKey}.", newlyUploadedKey);
                }
            }

            throw;
        }

        if (!string.IsNullOrEmpty(oldKeyToDelete))
        {
            try
            {
                await _fileStorage.DeleteAsync(oldKeyToDelete);
            }
            catch (Exception deleteEx)
            {
                _logger.LogWarning(deleteEx, "Failed to delete superseded S3 image {StorageKey}.", oldKeyToDelete);
            }
        }

        return MapToDto(image);
    }

    public async Task DeleteImageAsync(Guid weddingId, Guid imageId, Guid actorUserId)
    {
        var image = await _imageRepository.GetByIdAsync(imageId, weddingId)
            ?? throw new KeyNotFoundException("Photo not found.");

        await EnsureCanModifyImageAsync(weddingId, actorUserId, image);

        var storageKey = image.StorageKey;
        await _imageRepository.DeleteAsync(image);

        try
        {
            await _fileStorage.DeleteAsync(storageKey);
        }
        catch (Exception deleteEx)
        {
            _logger.LogWarning(deleteEx, "Failed to delete S3 image {StorageKey} after DB deletion.", storageKey);
        }
    }

    private async Task EnsureCanModifyImageAsync(Guid weddingId, Guid actorUserId, WeddingImage image)
    {
        var membership = await _weddingUserRepository.GetMembershipAsync(actorUserId, weddingId);
        if (membership == null)
        {
            throw new UnauthorizedAccessException("You do not have permission to modify this photo.");
        }

        var canManageAll = WeddingRolePermissions.HasPermission(membership.Role, WeddingPermission.ManageImages);
        if (!canManageAll && image.UploadedByUserId != actorUserId)
        {
            throw new UnauthorizedAccessException("Only managers or the person who uploaded this photo can modify it.");
        }
    }

    private static void ValidateImageInput(Stream content, string contentType, long length)
    {
        if (content == null || length <= 0)
        {
            throw new ArgumentException("Please choose an image file to upload.");
        }

        if (length > MaxImageBytes)
        {
            throw new ArgumentException("Images must be 10 MB or smaller.");
        }

        if (string.IsNullOrWhiteSpace(contentType) || !AllowedContentTypes.Contains(contentType))
        {
            throw new ArgumentException("Only JPEG, PNG, WebP, or GIF images are supported.");
        }
    }

    private static string? NormalizeCaption(string? caption)
    {
        if (string.IsNullOrWhiteSpace(caption))
        {
            return null;
        }

        var trimmed = caption.Trim();
        if (trimmed.Length > MaxCaptionLength)
        {
            throw new ArgumentException($"Caption must be {MaxCaptionLength} characters or fewer.");
        }

        return trimmed;
    }

    private static string GetSafeExtension(string fileName, string contentType)
    {
        var ext = Path.GetExtension(fileName);
        if (!string.IsNullOrWhiteSpace(ext) && ext.Length <= 10)
        {
            return ext.ToLowerInvariant();
        }

        return contentType.ToLowerInvariant() switch
        {
            "image/png" => ".png",
            "image/webp" => ".webp",
            "image/gif" => ".gif",
            _ => ".jpg"
        };
    }

    private static WeddingImageResponseDto MapToDto(WeddingImage image)
    {
        return new WeddingImageResponseDto
        {
            Id = image.Id,
            WeddingId = image.WeddingId,
            FileName = image.FileName,
            Category = image.Category,
            Caption = image.Caption,
            UploadedAt = image.UploadedAt,
            UploadedByUserId = image.UploadedByUserId,
            UploadedByName = image.UploadedByUser?.Name ?? "Collaborator",
            UploadedByHasProfileImage = !string.IsNullOrEmpty(image.UploadedByUser?.ProfileImageKey)
        };
    }
}
