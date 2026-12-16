using WeddingManager.Domain.Entities;


namespace WeddingManager.Application.Interfaces

{
    /// <summary>
    /// Persistence operations for wedding suppliers.
    /// </summary>
    public interface ISupplierRepository
    {
        /// <summary>
        /// Persists a new supplier.
        /// </summary>
        Task<Supplier> AddAsync(Supplier supplier);

        /// <summary>
        /// Finds a supplier (with documents) scoped to <paramref name="weddingId"/>.
        /// </summary>
        Task<Supplier?> GetByIdAsync(Guid id, Guid weddingId, bool includeArchived = false);

        /// <summary>
        /// Lists active (non-archived) suppliers for a wedding.
        /// </summary>
        Task<IEnumerable<Supplier>> GetAllAsync(Guid weddingId);

        /// <summary>
        /// Lists archived suppliers for a wedding.
        /// </summary>
        Task<IEnumerable<Supplier>> GetArchivedAsync(Guid weddingId);

        /// <summary>
        /// Updates supplier details or pipeline status.
        /// </summary>
        Task<Supplier> UpdateAsync(Supplier supplier);

        /// <summary>
        /// Persists the soft-archived state of a supplier.
        /// </summary>
        Task SoftDeleteAsync(Supplier supplier);

        /// <summary>
        /// Checks whether a supplier exists within <paramref name="weddingId"/>.
        /// </summary>
        Task<bool> ExistsAsync(Guid id, Guid weddingId, bool includeArchived = false);
    }
}