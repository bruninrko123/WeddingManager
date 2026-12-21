using System.Net.Mail;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Email;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.Options;
using WeddingManager.Application.Security;
using WeddingManager.Domain.Constants;
using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Services;

/// <summary>
/// Handles user registration, credential login, password reset, and profile lookup.
/// </summary>
public class AuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasherService _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly IPasswordResetTokenRepository _passwordResetTokenRepository;
    private readonly IEmailTemplateRenderer _emailTemplateRenderer;
    private readonly IEmailSender _emailSender;
    private readonly AppSettings _appSettings;
    private readonly IRequestDiagnostics _diagnostics;

    public AuthService(
        IUserRepository userRepository,
        IPasswordHasherService passwordHasher,
        ITokenService tokenService,
        IPasswordResetTokenRepository passwordResetTokenRepository,
        IEmailTemplateRenderer emailTemplateRenderer,
        IEmailSender emailSender,
        AppSettings appSettings,
        IRequestDiagnostics diagnostics)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _passwordResetTokenRepository = passwordResetTokenRepository;
        _emailTemplateRenderer = emailTemplateRenderer;
        _emailSender = emailSender;
        _appSettings = appSettings;
        _diagnostics = diagnostics;
    }

    /// <summary>
    /// Creates a new user account, hashes the password, and issues a JWT session response.
    /// </summary>
    public async Task<AuthResponseDto> RegisterAsync(RegisterRequestDto dto)
    {
        if (dto == null)
        {
            throw new ValidationException("Registration details are required.");
        }

        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ValidationException("Name is required.");
        }

        if (string.IsNullOrWhiteSpace(dto.Email))
        {
            throw new ValidationException("Email is required.");
        }

        if (string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Length < 6)
        {
            throw new ValidationException("Password must be at least 6 characters.");
        }

        // Normalize email before uniqueness checks so casing/whitespace variants map to one account.
        var normalizedEmail = NormalizeEmail(dto.Email);
        if (await _userRepository.EmailExistsAsync(normalizedEmail))
        {
            throw new ConflictException("An account with this email already exists.");
        }

        var preferredLanguage = string.IsNullOrWhiteSpace(dto.PreferredLanguage)
            ? SupportedLanguages.Default
            : SupportedLanguages.TryNormalize(dto.PreferredLanguage)
                ?? throw new ValidationException("Unsupported language.");

        var user = new User
        {
            Id = Guid.NewGuid(),
            Name = dto.Name.Trim(),
            Email = normalizedEmail,
            PreferredLanguage = preferredLanguage,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, dto.Password);

        await ExecuteDatabaseOperationAsync(
            "User",
            user.Id,
            "Register",
            "Creating user account in PostgreSQL.",
            () => _userRepository.AddAsync(user));

        return CreateAuthResponse(user);
    }

    /// <summary>
    /// Validates user credentials and returns a signed JWT session response.
    /// </summary>
    public async Task<AuthResponseDto> LoginAsync(LoginRequestDto dto)
    {
        if (dto == null)
        {
            throw new ValidationException("Login credentials are required.");
        }

        if (string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.Password))
        {
            throw new UnauthorizedException("Invalid email or password.");
        }

        // Normalize email before uniqueness checks so casing/whitespace variants map to one account.
        var normalizedEmail = NormalizeEmail(dto.Email);
        var user = await _userRepository.GetByEmailAsync(normalizedEmail);
        if (user == null || !_passwordHasher.VerifyPassword(user, user.PasswordHash, dto.Password))
        {
            throw new UnauthorizedException("Invalid email or password.");
        }

        return CreateAuthResponse(user);
    }

    /// <summary>
    /// Loads the authenticated user's profile summary.
    /// </summary>
    public async Task<UserDto> GetCurrentUserAsync(Guid userId)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null)
        {
            throw new NotFoundException("User not found.");
        }

        return MapUserDto(user);
    }

    /// <summary>
    /// Generates a single-use password reset link and emails it if the account exists.
    /// </summary>
    public async Task ForgotPasswordAsync(ForgotPasswordRequestDto dto, CancellationToken cancellationToken = default)
    {
        if (dto == null)
        {
            throw new ValidationException("Email request is required.");
        }

        if (string.IsNullOrWhiteSpace(dto.Email) || !MailAddress.TryCreate(dto.Email.Trim(), out _))
        {
            throw new ValidationException("Please enter a valid email address.");
        }

        var normalizedEmail = NormalizeEmail(dto.Email);
        var user = await _userRepository.GetByEmailAsync(normalizedEmail);
        if (user == null)
        {
            // Return silently to avoid revealing whether an email is registered.
            return;
        }

        _diagnostics.Record(
            "PasswordResetTokenInvalidationStarted",
            "Invalidating any prior active password reset tokens.",
            new { entity = "PasswordResetToken", userId = user.Id, operation = "ForgotPassword" });

        await _passwordResetTokenRepository.InvalidateActiveTokensForUserAsync(user.Id);

        _diagnostics.Record(
            "PasswordResetTokenInvalidationCompleted",
            "Prior active password reset tokens invalidated.",
            new { entity = "PasswordResetToken", userId = user.Id, operation = "ForgotPassword" });

        var rawToken = TokenSecurityHelper.GenerateUrlSafeToken();
        var tokenHash = TokenSecurityHelper.ComputeSha256Hex(rawToken);
        var now = DateTime.UtcNow;

        var resetTokenEntity = new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(30)
        };

        await ExecuteDatabaseOperationAsync(
            "PasswordResetToken",
            resetTokenEntity.Id,
            "ForgotPassword",
            "Persisting password reset token.",
            () => _passwordResetTokenRepository.AddAsync(resetTokenEntity),
            userId: user.Id);

        var resetUrl = $"{_appSettings.GetNormalizedFrontendUrl()}/reset-password?token={Uri.EscapeDataString(rawToken)}";

        _diagnostics.Record(
            "EmailRenderStarted",
            "Rendering password reset email template.",
            new { entity = "PasswordResetToken", entityId = resetTokenEntity.Id, userId = user.Id, operation = "ForgotPassword" });

        var renderedEmail = await _emailTemplateRenderer.RenderAsync(
            new PasswordResetEmailTemplate(user.Name, resetUrl, Language: user.PreferredLanguage),
            cancellationToken);

        _diagnostics.Record(
            "EmailRenderCompleted",
            "Password reset email template rendered.",
            new { entity = "PasswordResetToken", entityId = resetTokenEntity.Id, userId = user.Id, operation = "ForgotPassword" });

        _diagnostics.Record(
            "EmailDeliveryStarted",
            "Sending password reset email.",
            new { entity = "PasswordResetToken", entityId = resetTokenEntity.Id, userId = user.Id, operation = "ForgotPassword" });

        try
        {
            await _emailSender.SendAsync(
                user.Email,
                renderedEmail.Subject,
                renderedEmail.HtmlBody,
                renderedEmail.PlainTextBody,
                cancellationToken);

            _diagnostics.Record(
                "EmailDeliveryCompleted",
                "Password reset email sent.",
                new { entity = "PasswordResetToken", entityId = resetTokenEntity.Id, userId = user.Id, operation = "ForgotPassword" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "EmailDeliveryFailed",
                "Password reset email delivery failed.",
                new
                {
                    entity = "PasswordResetToken",
                    entityId = resetTokenEntity.Id,
                    userId = user.Id,
                    operation = "ForgotPassword",
                    exceptionType = ex.GetType().Name
                });
            throw;
        }
    }

    /// <summary>
    /// Validates a password reset token and updates the user's password hash.
    /// </summary>
    public async Task ResetPasswordAsync(ResetPasswordRequestDto dto)
    {
        if (dto == null)
        {
            throw new ValidationException("Password reset request is required.");
        }

        if (string.IsNullOrWhiteSpace(dto.Token))
        {
            throw new ValidationException("Invalid or expired password reset link.");
        }

        if (string.IsNullOrWhiteSpace(dto.NewPassword) || dto.NewPassword.Length < 6)
        {
            throw new ValidationException("Password must be at least 6 characters.");
        }

        var tokenHash = TokenSecurityHelper.ComputeSha256Hex(dto.Token.Trim());
        var resetToken = await _passwordResetTokenRepository.GetByTokenHashAsync(tokenHash);
        if (resetToken == null ||
            resetToken.UsedAt != null ||
            resetToken.ExpiresAt <= DateTime.UtcNow ||
            resetToken.User == null)
        {
            throw new ValidationException("Invalid or expired password reset link.");
        }

        resetToken.User.PasswordHash = _passwordHasher.HashPassword(resetToken.User, dto.NewPassword);
        resetToken.UsedAt = DateTime.UtcNow;

        await ExecuteDatabaseOperationAsync(
            "User",
            resetToken.User.Id,
            "ResetPassword",
            "Updating user password hash and marking reset token used.",
            () => _passwordResetTokenRepository.SaveChangesAsync(),
            changedFields: new[] { nameof(User.PasswordHash) });
    }

    private async Task ExecuteDatabaseOperationAsync(
        string entity,
        Guid entityId,
        string operation,
        string description,
        Func<Task> action,
        Guid? userId = null,
        string[]? changedFields = null)
    {
        _diagnostics.Record(
            "DatabaseSaveStarted",
            description,
            new
            {
                entity,
                entityId,
                userId,
                operation,
                changedFields,
                transactionStatus = "Pending"
            });

        try
        {
            await action();
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                $"{operation} committed.",
                new
                {
                    entity,
                    entityId,
                    userId,
                    operation,
                    changedFields,
                    transactionStatus = "Committed"
                });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                $"{operation} failed.",
                new
                {
                    entity,
                    entityId,
                    userId,
                    operation,
                    changedFields,
                    transactionStatus = "RolledBack",
                    exceptionType = ex.GetType().Name
                });
            throw;
        }
    }

    private AuthResponseDto CreateAuthResponse(User user)
    {
        return new AuthResponseDto
        {
            Token = _tokenService.GenerateToken(user),
            User = MapUserDto(user)
        };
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

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
