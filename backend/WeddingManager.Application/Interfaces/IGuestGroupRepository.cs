using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces;

public interface IGuestGroupRepository
{
    Task<List<GuestGroup>> GetAllByWeddingIdAsync(Guid weddingId);
    Task<GuestGroup?> GetByIdAsync(Guid weddingId, Guid groupId);
    Task<GuestGroup?> GetByConfirmCodeAsync(string confirmCode);
    Task<bool> ConfirmCodeExistsAsync(string confirmCode);
    Task<GuestGroup> AddAsync(GuestGroup group);
    Task AddRangeAsync(IEnumerable<GuestGroup> groups);
    Task<GuestGroup> UpdateAsync(GuestGroup group, IEnumerable<Guest>? addedGuests = null, IEnumerable<Guest>? removedGuests = null);
    Task DeleteAsync(GuestGroup group);
}
