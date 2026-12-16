using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Persistence operations for application <see cref="User"/> accounts.
/// </summary>
public interface IUserRepository
{
    /// <summary>
    /// Finds a user by primary key.
    /// </summary>
    Task<User?> GetByIdAsync(Guid id);

    /// <summary>
    /// Finds a user by lowercased, trimmed email address.
    /// </summary>
    Task<User?> GetByEmailAsync(string normalizedEmail);

    /// <summary>
    /// Checks whether an account already exists for the normalized email.
    /// </summary>
    Task<bool> EmailExistsAsync(string normalizedEmail);

    /// <summary>
    /// Persists a new user record.
    /// </summary>
    Task<User> AddAsync(User user);

    /// <summary>
    /// Persists updates to an existing user record.
    /// </summary>
    Task<User> UpdateAsync(User user);
}
