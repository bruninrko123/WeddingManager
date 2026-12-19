using Microsoft.Extensions.Logging;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Exceptions;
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
    private readonly IRequestDiagnostics _diagnostics;
    private readonly ILogger<WeddingImageService> _logger;

    public WeddingImageService(
        IWeddingImageRepository imageRepository,
        IWeddingRepository weddingRepository,
        IWeddingUserRepository weddingUserRepository,
        IUserRepository userRepository,
        IFileStorage fileStorage,
        IRequestDiagnostics diagnostics,
        ILogger<WeddingImageService> logger)
    {
        _imageRepository = imageRepository;
        _weddingRepository = weddingRepository;
        _weddingUserRepository = weddingUserRepository;
        _userRepository = userRepository;
        _fileStorage = fileStorage;
        _diagnostics = diagnostics;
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
            ?? throw new NotFoundException("Photo not found.");

        _diagnostics.Record(
            "AwsDownloadStarted",
            "Downloading wedding gallery image from S3.",
            new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey = image.StorageKey });

        try
        {
            var storedFile = await _fileStorage.DownloadAsync(image.StorageKey);
            _diagnostics.Record(
                "AwsDownloadCompleted",
                "Downloaded wedding gallery image from S3.",
                new { entity = "WeddingImage", entityId = imageId, weddingId });
            return storedFile;
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "AwsDownloadFailed",
                "Failed to download wedding gallery image from S3.",
                new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey = image.StorageKey, exceptionType = ex.GetType().Name });
            throw;
        }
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
            throw new NotFoundException("Wedding not found.");
        }

        var uploader = await _userRepository.GetByIdAsync(actorUserId)
            ?? throw new NotFoundException("Uploader account not found.");

        var extension = GetSafeExtension(fileName, contentType);
        var key = $"weddings/{weddingId}/images/{Guid.NewGuid()}{extension}";

        _diagnostics.Record(
            "WeddingImageUploadStarted",
            "Starting wedding gallery image upload flow.",
            new { entity = "WeddingImage", weddingId, actorUserId, contentType, length });

        _diagnostics.Record(
            "AwsUploadStarted",
            "Uploading wedding gallery image to S3.",
            new { entity = "WeddingImage", weddingId, storageKey = key, contentType, length });

        string storageKey;
        try
        {
            storageKey = await _fileStorage.UploadAsync(content, key, contentType);
            _diagnostics.Record(
                "AwsUploadCompleted",
                "Uploaded wedding gallery image to S3.",
                new { entity = "WeddingImage", weddingId, storageKey });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "AwsUploadFailed",
                "Failed to upload wedding gallery image to S3.",
                new { entity = "WeddingImage", weddingId, storageKey = key, exceptionType = ex.GetType().Name });
            throw;
        }

        var imageId = Guid.NewGuid();
        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Persisting wedding gallery image metadata to PostgreSQL.",
            new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey, transactionStatus = "Pending" });

        try
        {
            var resolvedCategory = category.HasValue && Enum.IsDefined(category.Value)
                ? category.Value
                : WeddingImageCategory.Other;

            var entity = new WeddingImage
            {
                Id = imageId,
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
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Wedding gallery image metadata committed to PostgreSQL.",
                new { entity = "WeddingImage", entityId = saved.Id, weddingId, transactionStatus = "Committed" });
            return MapToDto(saved);
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to persist wedding gallery image metadata to PostgreSQL.",
                new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey, transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });

            _diagnostics.Record(
                "CompensatingS3DeleteStarted",
                "Deleting orphaned S3 gallery image after DB failure.",
                new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey });

            try
            {
                await _fileStorage.DeleteAsync(storageKey);
                _diagnostics.Record(
                    "CompensatingS3DeleteCompleted",
                    "Deleted orphaned S3 gallery image after DB failure.",
                    new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey });
            }
            catch (Exception cleanupEx)
            {
                _diagnostics.Record(
                    "CompensatingS3DeleteFailed",
                    "Failed to delete orphaned S3 gallery image after DB failure.",
                    new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey, exceptionType = cleanupEx.GetType().Name });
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
            ?? throw new NotFoundException("Photo not found.");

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

            _diagnostics.Record(
                "AwsUploadStarted",
                "Uploading replacement wedding gallery image to S3.",
                new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey = newKey, contentType = resolvedContentType });

            try
            {
                newlyUploadedKey = await _fileStorage.UploadAsync(replacementFile, newKey, resolvedContentType);
                _diagnostics.Record(
                    "AwsUploadCompleted",
                    "Uploaded replacement wedding gallery image to S3.",
                    new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey = newlyUploadedKey });
            }
            catch (Exception ex)
            {
                _diagnostics.Record(
                    "AwsUploadFailed",
                    "Failed to upload replacement wedding gallery image to S3.",
                    new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey = newKey, exceptionType = ex.GetType().Name });
                throw;
            }

            oldKeyToDelete = image.StorageKey;
            image.StorageKey = newlyUploadedKey;
            image.ContentType = resolvedContentType;
            image.FileName = string.IsNullOrWhiteSpace(replacementFileName)
                ? $"photo{extension}"
                : Path.GetFileName(replacementFileName);
        }

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Updating wedding gallery image in PostgreSQL.",
            new { entity = "WeddingImage", entityId = imageId, weddingId, operation = "UpdateImage", hasReplacementFile = replacementFile != null, transactionStatus = "Pending" });

        try
        {
            await _imageRepository.UpdateAsync(image);
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Updated wedding gallery image in PostgreSQL.",
                new { entity = "WeddingImage", entityId = imageId, weddingId, operation = "UpdateImage", transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to update wedding gallery image in PostgreSQL.",
                new { entity = "WeddingImage", entityId = imageId, weddingId, operation = "UpdateImage", transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });

            if (!string.IsNullOrEmpty(newlyUploadedKey))
            {
                _diagnostics.Record(
                    "CompensatingS3DeleteStarted",
                    "Rolling back replacement S3 image after DB update failure.",
                    new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey = newlyUploadedKey });

                try
                {
                    await _fileStorage.DeleteAsync(newlyUploadedKey);
                    _diagnostics.Record(
                        "CompensatingS3DeleteCompleted",
                        "Rolled back replacement S3 image after DB update failure.",
                        new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey = newlyUploadedKey });
                }
                catch (Exception cleanupEx)
                {
                    _diagnostics.Record(
                        "CompensatingS3DeleteFailed",
                        "Failed to roll back replacement S3 image after DB update failure.",
                        new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey = newlyUploadedKey, exceptionType = cleanupEx.GetType().Name });
                    _logger.LogError(cleanupEx, "Failed to roll back replacement S3 image {StorageKey}.", newlyUploadedKey);
                }
            }

            throw;
        }

        if (!string.IsNullOrEmpty(oldKeyToDelete))
        {
            _diagnostics.Record(
                "SupersededS3DeleteStarted",
                "Deleting superseded wedding gallery image from S3.",
                new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey = oldKeyToDelete });

            try
            {
                await _fileStorage.DeleteAsync(oldKeyToDelete);
                _diagnostics.Record(
                    "SupersededS3DeleteCompleted",
                    "Deleted superseded wedding gallery image from S3.",
                    new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey = oldKeyToDelete });
            }
            catch (Exception deleteEx)
            {
                _diagnostics.Record(
                    "SupersededS3DeleteFailed",
                    "Failed to delete superseded wedding gallery image from S3.",
                    new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey = oldKeyToDelete, exceptionType = deleteEx.GetType().Name });
                _logger.LogWarning(deleteEx, "Failed to delete superseded S3 image {StorageKey}.", oldKeyToDelete);
            }
        }

        return MapToDto(image);
    }

    public async Task DeleteImageAsync(Guid weddingId, Guid imageId, Guid actorUserId)
    {
        var image = await _imageRepository.GetByIdAsync(imageId, weddingId)
            ?? throw new NotFoundException("Photo not found.");

        await EnsureCanModifyImageAsync(weddingId, actorUserId, image);

        var storageKey = image.StorageKey;
        _diagnostics.Record(
            "DatabaseDeleteStarted",
            "Deleting wedding gallery image metadata from PostgreSQL.",
            new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey, transactionStatus = "Pending" });

        try
        {
            await _imageRepository.DeleteAsync(image);
            _diagnostics.Record(
                "DatabaseDeleteCompleted",
                "Wedding gallery image metadata deleted from PostgreSQL.",
                new { entity = "WeddingImage", entityId = imageId, weddingId, transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseDeleteFailed",
                "Failed to delete wedding gallery image metadata from PostgreSQL.",
                new { entity = "WeddingImage", entityId = imageId, weddingId, transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }

        _diagnostics.Record(
            "AwsDeleteStarted",
            "Deleting wedding gallery image object from S3.",
            new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey });

        try
        {
            await _fileStorage.DeleteAsync(storageKey);
            _diagnostics.Record(
                "AwsDeleteCompleted",
                "Deleted wedding gallery image object from S3.",
                new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey });
        }
        catch (Exception deleteEx)
        {
            _diagnostics.Record(
                "AwsDeleteFailed",
                "Failed to delete wedding gallery image object from S3.",
                new { entity = "WeddingImage", entityId = imageId, weddingId, storageKey, exceptionType = deleteEx.GetType().Name });
            _logger.LogWarning(deleteEx, "Failed to delete S3 image {StorageKey} after DB deletion.", storageKey);
        }
    }

    private async Task EnsureCanModifyImageAsync(Guid weddingId, Guid actorUserId, WeddingImage image)
    {
        var membership = await _weddingUserRepository.GetMembershipAsync(actorUserId, weddingId);
        if (membership == null)
        {
            throw new ForbiddenException("You do not have permission to modify this photo.");
        }

        var canManageAll = WeddingRolePermissions.HasPermission(membership.Role, WeddingPermission.ManageImages);
        if (!canManageAll && image.UploadedByUserId != actorUserId)
        {
            throw new ForbiddenException("Only managers or the person who uploaded this photo can modify it.");
        }
    }

    private static void ValidateImageInput(Stream content, string contentType, long length)
    {
        if (content == null || length <= 0)
        {
            throw new ValidationException("Please choose an image file to upload.");
        }

        if (length > MaxImageBytes)
        {
            throw new ValidationException("Images must be 10 MB or smaller.");
        }

        if (string.IsNullOrWhiteSpace(contentType) || !AllowedContentTypes.Contains(contentType))
        {
            throw new ValidationException("Only JPEG, PNG, WebP, or GIF images are supported.");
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
            throw new ValidationException($"Caption must be {MaxCaptionLength} characters or fewer.");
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
