using WeddingManager.Domain.Entities;
using WeddingManager.Application.Interfaces;
using WeddingManager.Infraestructure.Persistence;
using Microsoft.EntityFrameworkCore;
using WeddingManager.Application.DTOs;
using System.Linq;

namespace WeddingManager.Infraestructure.Repositories
{
    /// <summary>
    /// EF Core repository for <see cref="SupplierDocument"/> metadata records.
    /// </summary>
    public class SupplierDocumentRepository : ISupplierDocumentRepository
    {
        private readonly AppDbContext _context;

        public SupplierDocumentRepository(AppDbContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public async Task<SupplierDocument> AddAsync(SupplierDocument supplierDocument)
        {
            _context.SupplierDocuments.Add(supplierDocument);
            await _context.SaveChangesAsync();

            return supplierDocument;
        }

        /// <inheritdoc />
        public async Task<SupplierDocument?> GetByIdAsync(Guid id)
        {
            return await _context.SupplierDocuments.FirstOrDefaultAsync(sd => sd.Id == id);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<SupplierDocumentDto>> GetAllBySupplierIdAsync(Guid supplierId)
        {
            return await _context.SupplierDocuments.Where(sd => sd.SupplierId == supplierId && !sd.IsArchived)
            .Select(sd => new SupplierDocumentDto
            {
                Id = sd.Id,
                FileName = sd.FileName,
                DocumentType = sd.DocumentType,
                UploadedAt = sd.UploadedAt,
            })  
            .ToListAsync();
        }

        /// <inheritdoc />
        public async Task<SupplierDocument> UpdateAsync(SupplierDocument supplierDocument)
        {
            
            await _context.SaveChangesAsync();

            return supplierDocument;
        }

        /// <inheritdoc />
        public async Task SoftDeleteAsync(SupplierDocument supplierDocument)
        {
            
            await _context.SaveChangesAsync();
        }
    }
}