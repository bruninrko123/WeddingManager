using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Persistence operations for <see cref="WeddingJoinRequest"/> records.
/// </summary>
public interface IWeddingJoinRequestRepository
{
    /// <summary>
    /// Lists pending join requests for a wedding (including requester user details), newest first.
    /// </summary>
    Task<IEnumerable<WeddingJoinRequest>> GetPendingByWeddingIdAsync(Guid weddingId);

    /// <summary>
    /// Finds an active pending join request for a specific user and wedding.
    /// </summary>
    Task<WeddingJoinRequest?> GetPendingByWeddingAndUserAsync(Guid weddingId, Guid userId);

    /// <summary>
    /// Loads a join request scoped to a wedding, including requester user and wedding details.
    /// </summary>
    Task<WeddingJoinRequest?> GetByIdAndWeddingIdAsync(Guid requestId, Guid weddingId);

    /// <summary>
    /// Persists a new join request.
    /// </summary>
    Task<WeddingJoinRequest> AddAsync(WeddingJoinRequest request);

    /// <summary>
    /// Saves pending tracked changes to the database.
    /// </summary>
    Task SaveChangesAsync();
}
