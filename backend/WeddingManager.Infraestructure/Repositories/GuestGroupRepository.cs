using Microsoft.EntityFrameworkCore;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Entities;
using WeddingManager.Infraestructure.Persistence;

namespace WeddingManager.Infraestructure.Repositories;

public class GuestGroupRepository : IGuestGroupRepository
{
    private readonly AppDbContext _context;

    public GuestGroupRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<GuestGroup>> GetAllByWeddingIdAsync(Guid weddingId)
    {
        return await _context.GuestGroups
            .Where(g => g.WeddingId == weddingId)
            .Include(g => g.Guests.OrderBy(p => p.DisplayOrder))
                .ThenInclude(p => p.UpdatedByUser)
            .OrderBy(g => g.CreatedAt)
            .ThenBy(g => g.Name)
            .ToListAsync();
    }

    public async Task<GuestGroup?> GetByIdAsync(Guid weddingId, Guid groupId)
    {
        return await _context.GuestGroups
            .Where(g => g.WeddingId == weddingId && g.Id == groupId)
            .Include(g => g.Guests.OrderBy(p => p.DisplayOrder))
                .ThenInclude(p => p.UpdatedByUser)
            .FirstOrDefaultAsync();
    }

    public async Task<GuestGroup?> GetByConfirmCodeAsync(string confirmCode)
    {
        return await _context.GuestGroups
            .Where(g => g.ConfirmCode == confirmCode)
            .Include(g => g.Wedding)
            .Include(g => g.Guests.OrderBy(p => p.DisplayOrder))
                .ThenInclude(p => p.UpdatedByUser)
            .FirstOrDefaultAsync();
    }

    public async Task<bool> ConfirmCodeExistsAsync(string confirmCode)
    {
        return await _context.GuestGroups.AnyAsync(g => g.ConfirmCode == confirmCode);
    }

    public async Task<GuestGroup> AddAsync(GuestGroup group)
    {
        _context.GuestGroups.Add(group);
        await _context.SaveChangesAsync();
        return group;
    }

    public async Task AddRangeAsync(IEnumerable<GuestGroup> groups)
    {
        _context.GuestGroups.AddRange(groups);
        await _context.SaveChangesAsync();
    }

    public async Task<GuestGroup> UpdateAsync(
        GuestGroup group,
        IEnumerable<Guest>? addedGuests = null,
        IEnumerable<Guest>? removedGuests = null)
    {
        if (addedGuests is not null)
        {
            foreach (var added in addedGuests)
            {
                _context.Guests.Add(added);
            }
        }

        if (removedGuests is not null)
        {
            foreach (var removed in removedGuests)
            {
                _context.Guests.Remove(removed);
            }
        }

        await _context.SaveChangesAsync();
        return group;
    }

    public async Task DeleteAsync(GuestGroup group)
    {
        _context.GuestGroups.Remove(group);
        await _context.SaveChangesAsync();
    }
}
