using Microsoft.EntityFrameworkCore;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;
using WeddingManager.Infraestructure.Persistence;

namespace WeddingManager.Infraestructure.Repositories;

/// <summary>
/// EF Core repository for wedding gallery images.
/// </summary>
public class WeddingImageRepository : IWeddingImageRepository
{
    private readonly AppDbContext _context;

    public WeddingImageRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<WeddingImage>> GetByWeddingIdAsync(
        Guid weddingId,
        WeddingImageCategory? category = null)
    {
        var query = _context.WeddingImages
            .Include(i => i.UploadedByUser)
            .Where(i => i.WeddingId == weddingId);

        if (category.HasValue)
        {
            query = query.Where(i => i.Category == category.Value);
        }

        return await query
            .OrderByDescending(i => i.UploadedAt)
            .ToListAsync();
    }

    public async Task<WeddingImage?> GetByIdAsync(Guid imageId, Guid weddingId)
    {
        return await _context.WeddingImages
            .Include(i => i.UploadedByUser)
            .FirstOrDefaultAsync(i => i.Id == imageId && i.WeddingId == weddingId);
    }

    public async Task<WeddingImage> AddAsync(WeddingImage image)
    {
        _context.WeddingImages.Add(image);
        await _context.SaveChangesAsync();
        return image;
    }

    public async Task<WeddingImage> UpdateAsync(WeddingImage image)
    {
        await _context.SaveChangesAsync();
        return image;
    }

    public async Task DeleteAsync(WeddingImage image)
    {
        _context.WeddingImages.Remove(image);
        await _context.SaveChangesAsync();
    }
}
