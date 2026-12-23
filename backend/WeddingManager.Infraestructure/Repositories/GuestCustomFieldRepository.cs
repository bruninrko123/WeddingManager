using Microsoft.EntityFrameworkCore;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Entities;
using WeddingManager.Infraestructure.Persistence;

namespace WeddingManager.Infraestructure.Repositories;

public class GuestCustomFieldRepository : IGuestCustomFieldRepository
{
    private readonly AppDbContext _context;

    public GuestCustomFieldRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<GuestCustomField>> GetAllByWeddingIdAsync(Guid weddingId)
    {
        return await _context.GuestCustomFields
            .Where(f => f.WeddingId == weddingId)
            .OrderBy(f => f.DisplayOrder)
            .ThenBy(f => f.CreatedAt)
            .ToListAsync();
    }

    public async Task<GuestCustomField?> GetByIdAsync(Guid weddingId, Guid fieldId)
    {
        return await _context.GuestCustomFields
            .FirstOrDefaultAsync(f => f.WeddingId == weddingId && f.Id == fieldId);
    }

    public async Task<bool> KeyExistsAsync(Guid weddingId, string key)
    {
        return await _context.GuestCustomFields
            .AnyAsync(f => f.WeddingId == weddingId && f.Key == key);
    }

    public async Task<GuestCustomField> AddAsync(GuestCustomField field)
    {
        _context.GuestCustomFields.Add(field);
        await _context.SaveChangesAsync();
        return field;
    }

    public async Task<GuestCustomField> UpdateAsync(GuestCustomField field)
    {
        await _context.SaveChangesAsync();
        return field;
    }

    public async Task DeleteAsync(GuestCustomField field)
    {
        _context.GuestCustomFields.Remove(field);
        await _context.SaveChangesAsync();
    }
}
