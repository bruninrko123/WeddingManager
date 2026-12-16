using Microsoft.EntityFrameworkCore;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;
using WeddingManager.Infraestructure.Persistence;

namespace WeddingManager.Infraestructure.Repositories;

/// <summary>
/// EF Core repository for per-wedding memberships (<see cref="WeddingUser"/>).
/// </summary>
public class WeddingUserRepository : IWeddingUserRepository
{
    private readonly AppDbContext _context;

    public WeddingUserRepository(AppDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<WeddingUser?> GetMembershipAsync(Guid userId, Guid weddingId)
    {
        return await _context.WeddingUsers
            .Include(wu => wu.User)
            .FirstOrDefaultAsync(wu => wu.UserId == userId && wu.WeddingId == weddingId);
    }

    /// <inheritdoc />
    public async Task<IEnumerable<WeddingUser>> GetMembersByWeddingIdAsync(Guid weddingId)
    {
        return await _context.WeddingUsers
            .Include(wu => wu.User)
            .Where(wu => wu.WeddingId == weddingId)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<WeddingUser> AddAsync(WeddingUser membership)
    {
        _context.WeddingUsers.Add(membership);
        await _context.SaveChangesAsync();
        return membership;
    }

    /// <inheritdoc />
    public async Task<WeddingUser> UpdateAsync(WeddingUser membership)
    {
        _context.WeddingUsers.Update(membership);
        await _context.SaveChangesAsync();
        return membership;
    }

    /// <inheritdoc />
    public async Task RemoveAsync(WeddingUser membership)
    {
        _context.WeddingUsers.Remove(membership);
        await _context.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task<int> CountOwnersAsync(Guid weddingId)
    {
        return await _context.WeddingUsers
            .CountAsync(wu => wu.WeddingId == weddingId && wu.Role == WeddingRole.Owner);
    }
}
