using System.Net.Mail;
using Microsoft.Extensions.Logging;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Constants;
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
    private readonly IRequestDiagnostics _diagnostics;
    private readonly ILogger<AccountService> _logger;

    public AccountService(
        IUserRepository userRepository,
        IPasswordHasherService passwordHasher,
        ITokenService tokenService,
        IFileStorage fileStorage,
        IRequestDiagnostics diagnostics,
        ILogger<AccountService> logger)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _fileStorage = fileStorage;
        _diagnostics = diagnostics;
        _logger = logger;
    }

    /// <summary>
    /// Updates the user's display name and optional short bio.
    /// </summary>
    public async Task<UserDto> UpdateProfileAsync(Guid userId, UpdateProfileDto dto)
    {
        if (dto == null)
        {
            throw new ValidationException("Profile details are required.");
        }

        var trimmedName = dto.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            throw new ValidationException("Name is required.");
        }

        if (trimmedName.Length > 120)
        {
            throw new ValidationException("Name cannot exceed 120 characters.");
        }

        var trimmedBio = string.IsNullOrWhiteSpace(dto.Bio) ? null : dto.Bio.Trim();
        if (trimmedBio != null && trimmedBio.Length > 300)
        {
            throw new ValidationException("Bio cannot exceed 300 characters.");
        }

        var user = await GetUserOrThrowAsync(userId);
        user.Name = trimmedName;
        user.Bio = trimmedBio;

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Updating user profile fields.",
            new
            {
                entity = "User",
                entityId = userId,
                operation = "UpdateProfile",
                changedFields = new[] { nameof(User.Name), nameof(User.Bio) },
                transactionStatus = "Pending"
            });

        try
        {
            await _userRepository.UpdateAsync(user);
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "User profile update committed.",
                new
                {
                    entity = "User",
                    entityId = userId,
                    operation = "UpdateProfile",
                    transactionStatus = "Committed"
                });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "User profile update failed.",
                new
                {
                    entity = "User",
                    entityId = userId,
                    operation = "UpdateProfile",
                    transactionStatus = "RolledBack",
                    exceptionType = ex.GetType().Name
                });
            throw;
        }

        return MapUserDto(user);
    }

    /// <summary>
    /// Updates the user's preferred UI and email language.
    /// </summary>
    public async Task<UserDto> UpdateLanguageAsync(Guid userId, UpdateLanguageDto dto)
    {
        if (dto == null)
        {
            throw new ValidationException("Language preference is required.");
        }

        var normalized = SupportedLanguages.TryNormalize(dto.PreferredLanguage)
            ?? throw new ValidationException("Unsupported language.");

        var user = await GetUserOrThrowAsync(userId);
        user.PreferredLanguage = normalized;

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Updating user preferred language.",
            new
            {
                entity = "User",
                entityId = userId,
                operation = "UpdateLanguage",
                changedFields = new[] { nameof(User.PreferredLanguage) },
                transactionStatus = "Pending"
            });

        try
        {
            await _userRepository.UpdateAsync(user);
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "User preferred language update committed.",
                new
                {
                    entity = "User",
                    entityId = userId,
                    operation = "UpdateLanguage",
                    transactionStatus = "Committed"
                });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "User preferred language update failed.",
                new
                {
                    entity = "User",
                    entityId = userId,
                    operation = "UpdateLanguage",
                    transactionStatus = "RolledBack",
                    exceptionType = ex.GetType().Name
                });
            throw;
        }

        return MapUserDto(user);
    }

    /// <summary>
    /// Verifies current password, updates the normalized email, and issues a refreshed JWT session.
    /// </summary>
    public async Task<AuthResponseDto> UpdateEmailAsync(Guid userId, UpdateEmailDto dto)
    {
        if (dto == null)
        {
            throw new ValidationException("Email update details are required.");
        }

        if (string.IsNullOrWhiteSpace(dto.CurrentPassword))
        {
            throw new ValidationException("Current password is required.");
        }

        var normalizedEmail = (dto.NewEmail ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedEmail) || !IsValidEmail(normalizedEmail))
        {
            throw new ValidationException("A valid email address is required.");
        }

        var user = await GetUserOrThrowAsync(userId);
        // Throw ValidationException (400 Bad Request) instead of UnauthorizedException (401)
        // so the frontend auth interceptor does not force-logout the user on a typo.
        if (!_passwordHasher.VerifyPassword(user, user.PasswordHash, dto.CurrentPassword))
        {
            throw new ValidationException("Current password is incorrect.");
        }

        if (!string.Equals(user.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase)
            && await _userRepository.EmailExistsAsync(normalizedEmail))
        {
            throw new ConflictException("An account with this email already exists.");
        }

        user.Email = normalizedEmail;
        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Updating user email address.",
            new
            {
                entity = "User",
                entityId = userId,
                operation = "UpdateEmail",
                changedFields = new[] { nameof(User.Email) },
                transactionStatus = "Pending"
            });

        try
        {
            await _userRepository.UpdateAsync(user);
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "User email update committed.",
                new
                {
                    entity = "User",
                    entityId = userId,
                    operation = "UpdateEmail",
                    transactionStatus = "Committed"
                });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "User email update failed.",
                new
                {
                    entity = "User",
                    entityId = userId,
                    operation = "UpdateEmail",
                    transactionStatus = "RolledBack",
                    exceptionType = ex.GetType().Name
                });
            throw;
        }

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
            throw new ValidationException("Password change details are required.");
        }

        if (string.IsNullOrWhiteSpace(dto.CurrentPassword))
        {
            throw new ValidationException("Current password is required.");
        }

        if (string.IsNullOrWhiteSpace(dto.NewPassword) || dto.NewPassword.Length < 6)
        {
            throw new ValidationException("New password must be at least 6 characters.");
        }

        var user = await GetUserOrThrowAsync(userId);
        if (!_passwordHasher.VerifyPassword(user, user.PasswordHash, dto.CurrentPassword))
        {
            throw new ValidationException("Current password is incorrect.");
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, dto.NewPassword);
        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Updating user password hash.",
            new
            {
                entity = "User",
                entityId = userId,
                operation = "ChangePassword",
                changedFields = new[] { nameof(User.PasswordHash) },
                transactionStatus = "Pending"
            });

        try
        {
            await _userRepository.UpdateAsync(user);
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "User password hash update committed.",
                new
                {
                    entity = "User",
                    entityId = userId,
                    operation = "ChangePassword",
                    transactionStatus = "Committed"
                });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "User password hash update failed.",
                new
                {
                    entity = "User",
                    entityId = userId,
                    operation = "ChangePassword",
                    transactionStatus = "RolledBack",
                    exceptionType = ex.GetType().Name
                });
            throw;
        }
    }

    /// <summary>
    /// Uploads a new profile avatar to object storage, replacing any previous avatar after DB persistence succeeds.
    /// </summary>
    public async Task<UserDto> UploadAvatarAsync(Guid userId, Stream file, string contentType, long fileSize)
    {
        if (file == null || fileSize <= 0)
        {
            throw new ValidationException("An image file is required.");
        }

        if (fileSize > MaxAvatarSizeBytes)
        {
            throw new ValidationException("Avatar image must be 5 MB or smaller.");
        }

        if (string.IsNullOrWhiteSpace(contentType) || !AllowedAvatarMimeTypes.TryGetValue(contentType, out var extension))
        {
            throw new ValidationException("Only JPEG, PNG, WebP, or GIF images are supported.");
        }

        var user = await GetUserOrThrowAsync(userId);
        var previousKey = user.ProfileImageKey;
        var key = $"users/{userId}/avatar/{Guid.NewGuid()}{extension}";

        _diagnostics.Record(
            "AvatarUploadStarted",
            "Starting avatar upload flow.",
            new { entity = "User", entityId = userId, operation = "AvatarUpload", contentType, fileSize });

        _diagnostics.Record(
            "AwsUploadStarted",
            "Uploading avatar object to S3.",
            new { entity = "User", entityId = userId, storageKey = key, contentType, fileSize });

        string storedKey;
        try
        {
            storedKey = await _fileStorage.UploadAsync(file, key, contentType);
            _diagnostics.Record(
                "AwsUploadCompleted",
                "Uploaded avatar object to S3.",
                new { entity = "User", entityId = userId, storageKey = storedKey });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "AwsUploadFailed",
                "S3 avatar upload failed.",
                new { entity = "User", entityId = userId, storageKey = key, exceptionType = ex.GetType().Name });
            throw;
        }

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Persisting new ProfileImageKey to PostgreSQL.",
            new
            {
                entity = "User",
                entityId = userId,
                operation = "AvatarUpload",
                changedFields = new[] { nameof(User.ProfileImageKey) },
                transactionStatus = "Pending"
            });

        try
        {
            user.ProfileImageKey = storedKey;
            await _userRepository.UpdateAsync(user);
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Persisted new ProfileImageKey to PostgreSQL.",
                new
                {
                    entity = "User",
                    entityId = userId,
                    operation = "AvatarUpload",
                    changedFields = new[] { nameof(User.ProfileImageKey) },
                    transactionStatus = "Committed"
                });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to persist ProfileImageKey to PostgreSQL.",
                new
                {
                    entity = "User",
                    entityId = userId,
                    operation = "AvatarUpload",
                    changedFields = new[] { nameof(User.ProfileImageKey) },
                    transactionStatus = "RolledBack",
                    exceptionType = ex.GetType().Name
                });

            _diagnostics.Record(
                "CompensatingS3DeleteStarted",
                "Deleting orphaned S3 avatar after DB failure.",
                new { entity = "User", entityId = userId, storageKey = storedKey });

            try
            {
                await _fileStorage.DeleteAsync(storedKey);
                _diagnostics.Record(
                    "CompensatingS3DeleteCompleted",
                    "Deleted orphaned S3 avatar after DB failure.",
                    new { entity = "User", entityId = userId, storageKey = storedKey });
            }
            catch (Exception cleanupEx)
            {
                _diagnostics.Record(
                    "CompensatingS3DeleteFailed",
                    "Failed to delete orphaned S3 avatar after DB failure.",
                    new { entity = "User", entityId = userId, storageKey = storedKey, exceptionType = cleanupEx.GetType().Name });
                _logger.LogError(cleanupEx, "Failed to cleanup avatar {StorageKey} after DB update failure.", storedKey);
            }
            throw;
        }

        if (!string.IsNullOrWhiteSpace(previousKey))
        {
            _diagnostics.Record(
                "PreviousAvatarDeleteStarted",
                "Deleting superseded avatar from S3.",
                new { entity = "User", entityId = userId, storageKey = previousKey });

            try
            {
                await _fileStorage.DeleteAsync(previousKey);
                _diagnostics.Record(
                    "PreviousAvatarDeleteCompleted",
                    "Deleted superseded avatar from S3.",
                    new { entity = "User", entityId = userId, storageKey = previousKey });
            }
            catch (Exception cleanupEx)
            {
                _diagnostics.Record(
                    "PreviousAvatarDeleteFailed",
                    "Failed to delete superseded avatar from S3.",
                    new { entity = "User", entityId = userId, storageKey = previousKey, exceptionType = cleanupEx.GetType().Name });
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
            _diagnostics.Record(
                "DatabaseSaveStarted",
                "Clearing user ProfileImageKey in PostgreSQL.",
                new
                {
                    entity = "User",
                    entityId = userId,
                    operation = "DeleteAvatar",
                    changedFields = new[] { nameof(User.ProfileImageKey) },
                    transactionStatus = "Pending"
                });

            try
            {
                user.ProfileImageKey = null;
                await _userRepository.UpdateAsync(user);
                _diagnostics.Record(
                    "DatabaseSaveCompleted",
                    "Cleared user ProfileImageKey in PostgreSQL.",
                    new
                    {
                        entity = "User",
                        entityId = userId,
                        operation = "DeleteAvatar",
                        transactionStatus = "Committed"
                    });
            }
            catch (Exception ex)
            {
                _diagnostics.Record(
                    "DatabaseSaveFailed",
                    "Failed to clear user ProfileImageKey in PostgreSQL.",
                    new
                    {
                        entity = "User",
                        entityId = userId,
                        operation = "DeleteAvatar",
                        transactionStatus = "RolledBack",
                        exceptionType = ex.GetType().Name
                    });
                throw;
            }

            _diagnostics.Record(
                "AwsDeleteStarted",
                "Deleting user avatar object from S3.",
                new { entity = "User", entityId = userId, storageKey = previousKey });

            try
            {
                await _fileStorage.DeleteAsync(previousKey);
                _diagnostics.Record(
                    "AwsDeleteCompleted",
                    "Deleted user avatar object from S3.",
                    new { entity = "User", entityId = userId, storageKey = previousKey });
            }
            catch (Exception cleanupEx)
            {
                _diagnostics.Record(
                    "AwsDeleteFailed",
                    "Failed to delete user avatar object from S3.",
                    new { entity = "User", entityId = userId, storageKey = previousKey, exceptionType = cleanupEx.GetType().Name });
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
            throw new NotFoundException("Avatar not found.");
        }

        _diagnostics.Record(
            "AwsDownloadStarted",
            "Downloading user avatar from S3.",
            new { entity = "User", entityId = userId, storageKey = user.ProfileImageKey });

        try
        {
            var file = await _fileStorage.DownloadAsync(user.ProfileImageKey);
            _diagnostics.Record(
                "AwsDownloadCompleted",
                "Downloaded user avatar from S3.",
                new { entity = "User", entityId = userId, storageKey = user.ProfileImageKey });
            return file;
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "AwsDownloadFailed",
                "Failed to download user avatar from S3.",
                new { entity = "User", entityId = userId, storageKey = user.ProfileImageKey, exceptionType = ex.GetType().Name });
            throw;
        }
    }

    private async Task<User> GetUserOrThrowAsync(Guid userId)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null)
        {
            throw new NotFoundException("User not found.");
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
            HasProfileImage = !string.IsNullOrWhiteSpace(user.ProfileImageKey),
            PreferredLanguage = SupportedLanguages.NormalizeOrDefault(user.PreferredLanguage)
        };
    }
}
