using System.Net.Mail;
using Microsoft.Extensions.Logging;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Services;

/// <summary>
/// Manages authenticated user profile, credentials, and avatar storage.
/// </summary>
public class AccountService
{
    private const long MaxAvatarSizeBytes = 5 * 1024 * 1024;
    private static readonly Dictionary<string, string> AllowedAvatarMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        ["image/gif"] = ".gif"
    };

    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasherService _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly IFileStorage _fileStorage;
    private readonly ILogger<AccountService> _logger;

    public AccountService(
        IUserRepository userRepository,
        IPasswordHasherService passwordHasher,
        ITokenService tokenService,
        IFileStorage fileStorage,
        ILogger<AccountService> logger)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _fileStorage = fileStorage;
        _logger = logger;
    }

    /// <summary>
    /// Updates the user's display name and optional short bio.
    /// </summary>
    public async Task<UserDto> UpdateProfileAsync(Guid userId, UpdateProfileDto dto)
    {
        if (dto == null)
        {
            throw new ArgumentNullException(nameof(dto));
        }

        var trimmedName = dto.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            throw new ArgumentException("Name is required.", nameof(dto.Name));
        }

        if (trimmedName.Length > 120)
        {
            throw new ArgumentException("Name cannot exceed 120 characters.", nameof(dto.Name));
        }

        var trimmedBio = string.IsNullOrWhiteSpace(dto.Bio) ? null : dto.Bio.Trim();
        if (trimmedBio != null && trimmedBio.Length > 300)
        {
            throw new ArgumentException("Bio cannot exceed 300 characters.", nameof(dto.Bio));
        }

        var user = await GetUserOrThrowAsync(userId);
        user.Name = trimmedName;
        user.Bio = trimmedBio;

        await _userRepository.UpdateAsync(user);
        return MapUserDto(user);
    }

    /// <summary>
    /// Verifies current password, updates the normalized email, and issues a refreshed JWT session.
    /// </summary>
    public async Task<AuthResponseDto> UpdateEmailAsync(Guid userId, UpdateEmailDto dto)
    {
        if (dto == null)
        {
            throw new ArgumentNullException(nameof(dto));
        }

        if (string.IsNullOrWhiteSpace(dto.CurrentPassword))
        {
            throw new ArgumentException("Current password is required.", nameof(dto.CurrentPassword));
        }

        var normalizedEmail = (dto.NewEmail ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedEmail) || !IsValidEmail(normalizedEmail))
        {
            throw new ArgumentException("A valid email address is required.", nameof(dto.NewEmail));
        }

        var user = await GetUserOrThrowAsync(userId);
        // Throw ArgumentException (400 Bad Request) instead of UnauthorizedAccessException (401)
        // so the frontend auth interceptor does not force-logout the user on a typo.
        if (!_passwordHasher.VerifyPassword(user, user.PasswordHash, dto.CurrentPassword))
        {
            throw new ArgumentException("Current password is incorrect.", nameof(dto.CurrentPassword));
        }

        if (!string.Equals(user.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase)
            && await _userRepository.EmailExistsAsync(normalizedEmail))
        {
            throw new InvalidOperationException("An account with this email already exists.");
        }

        user.Email = normalizedEmail;
        await _userRepository.UpdateAsync(user);

        return new AuthResponseDto
        {
            Token = _tokenService.GenerateToken(user),
            User = MapUserDto(user)
        };
    }

    /// <summary>
    /// Verifies the current password and updates the user's password hash.
    /// </summary>
    public async Task ChangePasswordAsync(Guid userId, ChangePasswordDto dto)
    {
        if (dto == null)
        {
            throw new ArgumentNullException(nameof(dto));
        }

        if (string.IsNullOrWhiteSpace(dto.CurrentPassword))
        {
            throw new ArgumentException("Current password is required.", nameof(dto.CurrentPassword));
        }

        if (string.IsNullOrWhiteSpace(dto.NewPassword) || dto.NewPassword.Length < 6)
        {
            throw new ArgumentException("New password must be at least 6 characters.", nameof(dto.NewPassword));
        }

        var user = await GetUserOrThrowAsync(userId);
        if (!_passwordHasher.VerifyPassword(user, user.PasswordHash, dto.CurrentPassword))
        {
            throw new ArgumentException("Current password is incorrect.", nameof(dto.CurrentPassword));
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, dto.NewPassword);
        await _userRepository.UpdateAsync(user);
    }

    /// <summary>
    /// Uploads a new profile avatar to object storage, replacing any previous avatar after DB persistence succeeds.
    /// </summary>
    public async Task<UserDto> UploadAvatarAsync(Guid userId, Stream file, string contentType, long fileSize)
    {
        if (file == null || fileSize <= 0)
        {
            throw new ArgumentException("An image file is required.", nameof(file));
        }

        if (fileSize > MaxAvatarSizeBytes)
        {
            throw new ArgumentException("Avatar image must be 5 MB or smaller.", nameof(fileSize));
        }

        if (string.IsNullOrWhiteSpace(contentType) || !AllowedAvatarMimeTypes.TryGetValue(contentType, out var extension))
        {
            throw new ArgumentException("Only JPEG, PNG, WebP, or GIF images are supported.", nameof(contentType));
        }

        var user = await GetUserOrThrowAsync(userId);
        var previousKey = user.ProfileImageKey;
        var key = $"users/{userId}/avatar/{Guid.NewGuid()}{extension}";

        var storedKey = await _fileStorage.UploadAsync(file, key, contentType);
        try
        {
            user.ProfileImageKey = storedKey;
            await _userRepository.UpdateAsync(user);
        }
        catch
        {
            try
            {
                await _fileStorage.DeleteAsync(storedKey);
            }
            catch (Exception cleanupEx)
            {
                _logger.LogError(cleanupEx, "Failed to cleanup avatar {StorageKey} after DB update failure.", storedKey);
            }
            throw;
        }

        if (!string.IsNullOrWhiteSpace(previousKey))
        {
            try
            {
                await _fileStorage.DeleteAsync(previousKey);
            }
            catch (Exception cleanupEx)
            {
                _logger.LogWarning(cleanupEx, "Failed to delete previous avatar {StorageKey} for user {UserId}.", previousKey, userId);
            }
        }

        return MapUserDto(user);
    }

    /// <summary>
    /// Clears the user's profile image reference and deletes the stored S3 object.
    /// </summary>
    public async Task<UserDto> DeleteAvatarAsync(Guid userId)
    {
        var user = await GetUserOrThrowAsync(userId);
        var previousKey = user.ProfileImageKey;

        if (!string.IsNullOrWhiteSpace(previousKey))
        {
            user.ProfileImageKey = null;
            await _userRepository.UpdateAsync(user);

            try
            {
                await _fileStorage.DeleteAsync(previousKey);
            }
            catch (Exception cleanupEx)
            {
                _logger.LogWarning(cleanupEx, "Failed to delete avatar {StorageKey} for user {UserId}.", previousKey, userId);
            }
        }

        return MapUserDto(user);
    }

    /// <summary>
    /// Downloads a user's stored avatar image from private object storage.
    /// </summary>
    public async Task<StoredFile> GetUserAvatarAsync(Guid userId)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null || string.IsNullOrWhiteSpace(user.ProfileImageKey))
        {
            throw new KeyNotFoundException("Avatar not found.");
        }

        return await _fileStorage.DownloadAsync(user.ProfileImageKey);
    }

    private async Task<User> GetUserOrThrowAsync(Guid userId)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null)
        {
            throw new KeyNotFoundException("User not found.");
        }
        return user;
    }

    private static bool IsValidEmail(string email)
    {
        try
        {
            var address = new MailAddress(email);
            return string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static UserDto MapUserDto(User user)
    {
        return new UserDto
        {
            Id = user.Id,
            Name = user.Name,
            Email = user.Email,
            Bio = user.Bio,
            HasProfileImage = !string.IsNullOrWhiteSpace(user.ProfileImageKey)
        };
    }
}
