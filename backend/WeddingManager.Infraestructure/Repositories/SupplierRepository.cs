using WeddingManager.Domain.Entities;
using WeddingManager.Application.Interfaces;
using WeddingManager.Infraestructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace WeddingManager.Infraestructure.Repositories
{
    public class SupplierRepository : ISupplierRepository
    {
        private readonly AppDbContext _context;

        public SupplierRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Supplier> AddAsync(Supplier supplier)
        {
            _context.Suppliers.Add(supplier);
            await _context.SaveChangesAsync();

            return supplier;
        }

        public async Task<Supplier?> GetByIdAsync(Guid id, Guid weddingId)
        {
            return await _context.Suppliers
                .Include(s => s.SupplierDocuments)
                .FirstOrDefaultAsync(s => s.Id == id && !s.IsArchived && s.WeddingId == weddingId);
        }

        public async Task<IEnumerable<Supplier>> GetAllAsync(Guid weddingId)
        {
            return await _context.Suppliers
                .Include(s => s.SupplierDocuments)
                .Where(s => s.WeddingId == weddingId && !s.IsArchived)
                .ToListAsync();
        }
        

        public async Task<IEnumerable<Supplier>> GetArchivedAsync(Guid weddingId)
        {
            return await _context.Suppliers
                .Include(s => s.SupplierDocuments)
                .Where(s => s.WeddingId == weddingId && s.IsArchived)
                .ToListAsync();
        }

        public async Task<Supplier> UpdateAsync(Supplier supplier)
        {

            await _context.SaveChangesAsync();

            return supplier;
        }

        public async Task SoftDeleteAsync(Supplier supplier)
        {
            await _context.SaveChangesAsync();
        }

        public async Task<bool> ExistsAsync(Guid id, Guid weddingId)
        {
            return await _context.Suppliers.AnyAsync(s => s.Id == id && s.WeddingId == weddingId && !s.IsArchived);
        }
    }
}