using WeddingManager.Application.DTOs;
using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces
{
    /// <summary>
    /// Persistence operations for supplier document metadata.
    /// </summary>
    public interface ISupplierDocumentRepository
    {
        /// <summary>
        /// Persists metadata for an uploaded supplier document.
        /// </summary>
        Task<SupplierDocument> AddAsync(SupplierDocument supplierDocument);

        /// <summary>
        /// Finds a document record by ID.
        /// </summary>
        Task<SupplierDocument?> GetByIdAsync(Guid id);

        /// <summary>
        /// Lists active (non-archived) document summaries for a supplier.
        /// </summary>
        Task<IEnumerable<SupplierDocumentDto>> GetAllBySupplierIdAsync(Guid supplierId);

        /// <summary>
        /// Updates an existing document record.
        /// </summary>
        Task<SupplierDocument> UpdateAsync(SupplierDocument supplierDocument);

        /// <summary>
        /// Persists the soft-archived state of a document.
        /// </summary>
        Task SoftDeleteAsync(SupplierDocument supplierDocument);
    }
}