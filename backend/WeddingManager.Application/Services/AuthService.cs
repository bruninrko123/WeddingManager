using WeddingManager.Application.DTOs;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Services;

/// <summary>
/// Handles user registration, credential login, and profile lookup.
/// </summary>
public class AuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasherService _passwordHasher;
    private readonly ITokenService _tokenService;

    public AuthService(
        IUserRepository userRepository,
        IPasswordHasherService passwordHasher,
        ITokenService tokenService)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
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
