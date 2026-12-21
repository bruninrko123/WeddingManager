using Microsoft.EntityFrameworkCore;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;
using WeddingManager.Infraestructure.Persistence;

namespace WeddingManager.Infraestructure.Repositories;

/// <summary>
/// EF Core repository for <see cref="WeddingJoinRequest"/> records.
/// </summary>
public class WeddingJoinRequestRepository : IWeddingJoinRequestRepository
{
    private readonly AppDbContext _context;

    public WeddingJoinRequestRepository(AppDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<IEnumerable<WeddingJoinRequest>> GetPendingByWeddingIdAsync(Guid weddingId)
    {
        return await _context.WeddingJoinRequests
            .Include(r => r.User)
            .Where(r => r.WeddingId == weddingId && r.Status == JoinRequestStatus.Pending)
            .OrderByDescending(r => r.RequestedAt)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<WeddingJoinRequest?> GetPendingByWeddingAndUserAsync(Guid weddingId, Guid userId)
    {
        return await _context.WeddingJoinRequests
            .FirstOrDefaultAsync(r =>
                r.WeddingId == weddingId &&
                r.UserId == userId &&
                r.Status == JoinRequestStatus.Pending);
    }

    /// <inheritdoc />
    public async Task<WeddingJoinRequest?> GetByIdAndWeddingIdAsync(Guid requestId, Guid weddingId)
    {
        return await _context.WeddingJoinRequests
            .Include(r => r.User)
            .Include(r => r.Wedding)
            .FirstOrDefaultAsync(r => r.Id == requestId && r.WeddingId == weddingId);
    }

    /// <inheritdoc />
    public async Task<WeddingJoinRequest> AddAsync(WeddingJoinRequest request)
    {
        _context.WeddingJoinRequests.Add(request);
        await _context.SaveChangesAsync();
        return request;
    }

    /// <inheritdoc />
    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }
}
