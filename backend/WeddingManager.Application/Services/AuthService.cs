using System.Net.Mail;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Email;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.Options;
using WeddingManager.Application.Security;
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

    public AuthService(
        IUserRepository userRepository,
        IPasswordHasherService passwordHasher,
        ITokenService tokenService,
        IPasswordResetTokenRepository passwordResetTokenRepository,
        IEmailTemplateRenderer emailTemplateRenderer,
        IEmailSender emailSender,
        AppSettings appSettings)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _passwordResetTokenRepository = passwordResetTokenRepository;
        _emailTemplateRenderer = emailTemplateRenderer;
        _emailSender = emailSender;
        _appSettings = appSettings;
    }

    /// <summary>
    /// Creates a new user account, hashes the password, and issues a JWT session response.
    /// </summary>
    public async Task<AuthResponseDto> RegisterAsync(RegisterRequestDto dto)
    {
        if (dto == null)
        {
            throw new ArgumentNullException(nameof(dto));
        }

        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ArgumentException("Name is required.", nameof(dto.Name));
        }

        if (string.IsNullOrWhiteSpace(dto.Email))
        {
            throw new ArgumentException("Email is required.", nameof(dto.Email));
        }

        if (string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Length < 6)
        {
            throw new ArgumentException("Password must be at least 6 characters.", nameof(dto.Password));
        }

        // Normalize email before uniqueness checks so casing/whitespace variants map to one account.
        var normalizedEmail = NormalizeEmail(dto.Email);
        if (await _userRepository.EmailExistsAsync(normalizedEmail))
        {
            throw new InvalidOperationException("An account with this email already exists.");
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Name = dto.Name.Trim(),
            Email = normalizedEmail,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, dto.Password);

        await _userRepository.AddAsync(user);

        return CreateAuthResponse(user);
    }

    /// <summary>
    /// Validates user credentials and returns a signed JWT session response.
    /// </summary>
    public async Task<AuthResponseDto> LoginAsync(LoginRequestDto dto)
    {
        if (dto == null)
        {
            throw new ArgumentNullException(nameof(dto));
        }

        if (string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.Password))
        {
            throw new UnauthorizedAccessException("Invalid email or password.");
        }

        // Normalize email before uniqueness checks so casing/whitespace variants map to one account.
        var normalizedEmail = NormalizeEmail(dto.Email);
        var user = await _userRepository.GetByEmailAsync(normalizedEmail);
        if (user == null || !_passwordHasher.VerifyPassword(user, user.PasswordHash, dto.Password))
        {
            throw new UnauthorizedAccessException("Invalid email or password.");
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
            throw new KeyNotFoundException("User not found.");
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
            throw new ArgumentNullException(nameof(dto));
        }

        if (string.IsNullOrWhiteSpace(dto.Email) || !MailAddress.TryCreate(dto.Email.Trim(), out _))
        {
            throw new ArgumentException("Please enter a valid email address.", nameof(dto.Email));
        }

        var normalizedEmail = NormalizeEmail(dto.Email);
        var user = await _userRepository.GetByEmailAsync(normalizedEmail);
        if (user == null)
        {
            // Return silently to avoid revealing whether an email is registered.
            return;
        }

        await _passwordResetTokenRepository.InvalidateActiveTokensForUserAsync(user.Id);

        var rawToken = TokenSecurityHelper.GenerateUrlSafeToken();
        var tokenHash = TokenSecurityHelper.ComputeSha256Hex(rawToken);
        var now = DateTime.UtcNow;

        await _passwordResetTokenRepository.AddAsync(new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(30)
        });

        var resetUrl = $"{_appSettings.GetNormalizedFrontendUrl()}/reset-password?token={Uri.EscapeDataString(rawToken)}";
        var renderedEmail = await _emailTemplateRenderer.RenderAsync(
            new PasswordResetEmailTemplate(user.Name, resetUrl),
            cancellationToken);

        await _emailSender.SendAsync(
            user.Email,
            renderedEmail.Subject,
            renderedEmail.HtmlBody,
            renderedEmail.PlainTextBody,
            cancellationToken);
    }

    /// <summary>
    /// Validates a password reset token and updates the user's password hash.
    /// </summary>
    public async Task ResetPasswordAsync(ResetPasswordRequestDto dto)
    {
        if (dto == null)
        {
            throw new ArgumentNullException(nameof(dto));
        }

        if (string.IsNullOrWhiteSpace(dto.Token))
        {
            throw new ArgumentException("Invalid or expired password reset link.", nameof(dto.Token));
        }

        if (string.IsNullOrWhiteSpace(dto.NewPassword) || dto.NewPassword.Length < 6)
        {
            throw new ArgumentException("Password must be at least 6 characters.", nameof(dto.NewPassword));
        }

        var tokenHash = TokenSecurityHelper.ComputeSha256Hex(dto.Token.Trim());
        var resetToken = await _passwordResetTokenRepository.GetByTokenHashAsync(tokenHash);
        if (resetToken == null ||
            resetToken.UsedAt != null ||
            resetToken.ExpiresAt <= DateTime.UtcNow ||
            resetToken.User == null)
        {
            throw new ArgumentException("Invalid or expired password reset link.");
        }

        resetToken.User.PasswordHash = _passwordHasher.HashPassword(resetToken.User, dto.NewPassword);
        resetToken.UsedAt = DateTime.UtcNow;
        await _passwordResetTokenRepository.SaveChangesAsync();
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
            HasProfileImage = !string.IsNullOrWhiteSpace(user.ProfileImageKey)
        };
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
