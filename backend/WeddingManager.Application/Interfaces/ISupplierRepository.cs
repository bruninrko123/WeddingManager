using WeddingManager.Domain.Entities;


namespace WeddingManager.Application.Interfaces

{
    public interface ISupplierRepository
    {
        Task<Supplier> AddAsync(Supplier supplier);

        Task<Supplier?> GetByIdAsync(Guid id, Guid weddingId);

        Task<IEnumerable<Supplier>> GetAllAsync(Guid weddingId);

        Task<IEnumerable<Supplier>> GetArchivedAsync(Guid weddingId);

        Task<Supplier> UpdateAsync(Supplier supplier);

        Task SoftDeleteAsync(Supplier supplier);

        Task<bool> ExistsAsync(Guid id, Guid weddingId);
    }
}