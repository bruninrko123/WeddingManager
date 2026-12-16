using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.Interfaces
{
    public interface IWeddingRepository
    {
        Task<Wedding> AddAsync(Wedding wedding);

        Task<Wedding> AddWithOwnerAsync(Wedding wedding, Guid ownerUserId);

        Task<Wedding> GetByIdAsync(Guid id);

        Task<IEnumerable<Wedding>> GetAllAsync();

        Task<IEnumerable<(Wedding Wedding, WeddingRole Role)>> GetAllByUserIdAsync(Guid userId);

        Task<Wedding> UpdateAsync(Wedding wedding);

        Task DeleteAsync(Wedding wedding);
    }

    
}
