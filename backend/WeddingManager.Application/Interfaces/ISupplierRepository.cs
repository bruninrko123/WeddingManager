using WeddingManager.Domain.Entities;


namespace WeddingManager.Application.Interfaces

{
    public interface ISupplierRepository
    {
        Task<Supplier> AddAsync(Supplier supplier);

        Task<Supplier?> GetByIdAsync(Guid id);

        Task<IEnumerable<Supplier>> GetAllAsync();

        Task<IEnumerable<Supplier>> GetArchivedAsync();

        Task<Supplier> UpdateAsync(Supplier supplier);

        Task SoftDeleteAsync(Supplier supplier);
    }
}