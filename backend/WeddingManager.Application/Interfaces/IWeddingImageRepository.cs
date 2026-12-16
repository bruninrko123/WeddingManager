using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Persistence operations for <see cref="WeddingImage"/> gallery entries.
/// </summary>
public interface IWeddingImageRepository
{
    Task<IEnumerable<WeddingImage>> GetByWeddingIdAsync(Guid weddingId, WeddingImageCategory? category = null);
    Task<WeddingImage?> GetByIdAsync(Guid imageId, Guid weddingId);
    Task<WeddingImage> AddAsync(WeddingImage image);
    Task<WeddingImage> UpdateAsync(WeddingImage image);
    Task DeleteAsync(WeddingImage image);
}
