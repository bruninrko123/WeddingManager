using WeddingManager.Application.DTOs;
using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces
{
    public interface ISupplierDocumentRepository
    {
        Task<SupplierDocument> AddAsync(SupplierDocument supplierDocument);

        Task<SupplierDocument?> GetByIdAsync(Guid id);

        Task<IEnumerable<SupplierDocumentDto>> GetAllBySupplierIdAsync(Guid supplierId);

        Task<SupplierDocument> UpdateAsync(SupplierDocument supplierDocument);

        Task SoftDeleteAsync(SupplierDocument supplierDocument);
    }
}