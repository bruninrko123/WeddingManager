using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Hashes and verifies user passwords without exposing the underlying Identity implementation.
/// </summary>
public interface IPasswordHasherService
{
    /// <summary>
    /// Generates a salted hash for <paramref name="password"/> scoped to <paramref name="user"/>.
    /// </summary>
    string HashPassword(User user, string password);

    /// <summary>
    /// Verifies a plain-text password against the stored <paramref name="passwordHash"/>.
    /// </summary>
    bool VerifyPassword(User user, string passwordHash, string providedPassword);
}
