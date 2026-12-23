using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces;

public interface IGuestCustomFieldRepository
{
    Task<List<GuestCustomField>> GetAllByWeddingIdAsync(Guid weddingId);
    Task<GuestCustomField?> GetByIdAsync(Guid weddingId, Guid fieldId);
    Task<bool> KeyExistsAsync(Guid weddingId, string key);
    Task<GuestCustomField> AddAsync(GuestCustomField field);
    Task<GuestCustomField> UpdateAsync(GuestCustomField field);
    Task DeleteAsync(GuestCustomField field);
}
