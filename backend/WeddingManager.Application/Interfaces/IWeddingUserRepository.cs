using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces;

public interface IWeddingUserRepository
{
    Task<WeddingUser?> GetMembershipAsync(Guid userId, Guid weddingId);
    Task<IEnumerable<WeddingUser>> GetMembersByWeddingIdAsync(Guid weddingId);
    Task<WeddingUser> AddAsync(WeddingUser membership);
    Task<WeddingUser> UpdateAsync(WeddingUser membership);
    Task RemoveAsync(WeddingUser membership);
    Task<int> CountOwnersAsync(Guid weddingId);
}
