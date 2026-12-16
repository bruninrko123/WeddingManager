using WeddingManager.Domain.Entities;
using WeddingManager.Application.Interfaces;
using WeddingManager.Infraestructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace WeddingManager.Infraestructure.Repositories
{
    /// <summary>
    /// EF Core repository for active and archived <see cref="Supplier"/> records.
    /// </summary>
    public class SupplierRepository : ISupplierRepository
    {
        private readonly AppDbContext _context;

        public SupplierRepository(AppDbContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public async Task<Supplier> AddAsync(Supplier supplier)
        {
            _context.Suppliers.Add(supplier);
            await _context.SaveChangesAsync();

            return supplier;
        }

        /// <inheritdoc />
        public async Task<Supplier?> GetByIdAsync(Guid id, Guid weddingId, bool includeArchived = false)
        {
            // Eager-load documents and optionally exclude archived suppliers.
            return await _context.Suppliers
                .Include(s => s.SupplierDocuments)
                .FirstOrDefaultAsync(s => s.Id == id && s.WeddingId == weddingId && (includeArchived || !s.IsArchived));
        }

        /// <inheritdoc />
        public async Task<IEnumerable<Supplier>> GetAllAsync(Guid weddingId)
        {
            return await _context.Suppliers
                .Include(s => s.SupplierDocuments)
                .Where(s => s.WeddingId == weddingId && !s.IsArchived)
                .ToListAsync();
        }
        

        /// <inheritdoc />
        public async Task<IEnumerable<Supplier>> GetArchivedAsync(Guid weddingId)
        {
            return await _context.Suppliers
                .Include(s => s.SupplierDocuments)
                .Where(s => s.WeddingId == weddingId && s.IsArchived)
                .ToListAsync();
        }

        /// <inheritdoc />
        public async Task<Supplier> UpdateAsync(Supplier supplier)
        {
            // Relies on the entity already being tracked by the current DbContext.
            await _context.SaveChangesAsync();

            return supplier;
        }

        /// <inheritdoc />
        public async Task SoftDeleteAsync(Supplier supplier)
        {
            await _context.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task<bool> ExistsAsync(Guid id, Guid weddingId, bool includeArchived = false)
        {
            return await _context.Suppliers.AnyAsync(s => s.Id == id && s.WeddingId == weddingId && (includeArchived || !s.IsArchived));
        }
    }
}