using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Persistence operations for per-wedding user memberships and roles.
/// </summary>
public interface IWeddingUserRepository
{
    /// <summary>
    /// Retrieves a user's membership record for a wedding, or null if they are not a member.
    /// </summary>
    Task<WeddingUser?> GetMembershipAsync(Guid userId, Guid weddingId);

    /// <summary>
    /// Lists all memberships (with user details) belonging to a wedding.
    /// </summary>
    Task<IEnumerable<WeddingUser>> GetMembersByWeddingIdAsync(Guid weddingId);

    /// <summary>
    /// Adds a new wedding membership.
    /// </summary>
    Task<WeddingUser> AddAsync(WeddingUser membership);

    /// <summary>
    /// Persists role or metadata changes to an existing membership.
    /// </summary>
    Task<WeddingUser> UpdateAsync(WeddingUser membership);

    /// <summary>
    /// Removes a user's membership from a wedding.
    /// </summary>
    Task RemoveAsync(WeddingUser membership);

    /// <summary>
    /// Counts how many <see cref="Domain.Enums.WeddingRole.Owner"/> members remain in a wedding.
    /// </summary>
    Task<int> CountOwnersAsync(Guid weddingId);
}
