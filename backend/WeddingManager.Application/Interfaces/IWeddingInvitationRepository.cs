using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Persistence operations for <see cref="WeddingInvitation"/> records.
/// </summary>
public interface IWeddingInvitationRepository
{
    Task<IEnumerable<WeddingInvitation>> GetPendingByWeddingIdAsync(Guid weddingId);
    Task<WeddingInvitation?> GetActiveByWeddingAndEmailAsync(Guid weddingId, string normalizedEmail);
    Task<WeddingInvitation?> GetByIdAndWeddingIdAsync(Guid invitationId, Guid weddingId);
    Task<WeddingInvitation?> GetByTokenHashAsync(string tokenHash);
    Task<WeddingInvitation> AddAsync(WeddingInvitation invitation);
    Task SaveChangesAsync();
}
