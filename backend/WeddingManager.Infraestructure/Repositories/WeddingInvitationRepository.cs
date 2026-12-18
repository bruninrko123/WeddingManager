using Microsoft.EntityFrameworkCore;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Entities;
using WeddingManager.Infraestructure.Persistence;

namespace WeddingManager.Infraestructure.Repositories;

/// <summary>
/// EF Core repository for <see cref="WeddingInvitation"/> records.
/// </summary>
public class WeddingInvitationRepository : IWeddingInvitationRepository
{
    private readonly AppDbContext _context;

    public WeddingInvitationRepository(AppDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<IEnumerable<WeddingInvitation>> GetPendingByWeddingIdAsync(Guid weddingId)
    {
        var now = DateTime.UtcNow;
        return await _context.WeddingInvitations
            .Include(i => i.InvitedByUser)
            .Where(i => i.WeddingId == weddingId && i.AcceptedAt == null && i.RevokedAt == null && i.ExpiresAt > now)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<WeddingInvitation?> GetActiveByWeddingAndEmailAsync(Guid weddingId, string normalizedEmail)
    {
        var now = DateTime.UtcNow;
        return await _context.WeddingInvitations
            .FirstOrDefaultAsync(i =>
                i.WeddingId == weddingId &&
                i.Email == normalizedEmail &&
                i.AcceptedAt == null &&
                i.RevokedAt == null &&
                i.ExpiresAt > now);
    }

    /// <inheritdoc />
    public async Task<WeddingInvitation?> GetByIdAndWeddingIdAsync(Guid invitationId, Guid weddingId)
    {
        return await _context.WeddingInvitations
            .Include(i => i.Wedding)
            .Include(i => i.InvitedByUser)
            .FirstOrDefaultAsync(i => i.Id == invitationId && i.WeddingId == weddingId);
    }

    /// <inheritdoc />
    public async Task<WeddingInvitation?> GetByTokenHashAsync(string tokenHash)
    {
        return await _context.WeddingInvitations
            .Include(i => i.Wedding)
            .Include(i => i.InvitedByUser)
            .FirstOrDefaultAsync(i => i.TokenHash == tokenHash);
    }

    /// <inheritdoc />
    public async Task<WeddingInvitation> AddAsync(WeddingInvitation invitation)
    {
        _context.WeddingInvitations.Add(invitation);
        await _context.SaveChangesAsync();
        return invitation;
    }

    /// <inheritdoc />
    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }
}
