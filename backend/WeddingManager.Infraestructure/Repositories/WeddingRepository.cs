using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;
using WeddingManager.Application.Interfaces;
using WeddingManager.Infraestructure.Persistence;
using Microsoft.EntityFrameworkCore;


namespace WeddingManager.Infraestructure.Repositories
{
    public class WeddingRepository : IWeddingRepository
    {
        private readonly AppDbContext _context;

        public WeddingRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Wedding> AddAsync(Wedding wedding)
        {
            _context.Weddings.Add(wedding);
            await _context.SaveChangesAsync();

            return wedding;
        }

        public async Task<Wedding> AddWithOwnerAsync(Wedding wedding, Guid ownerUserId)
        {
            _context.Weddings.Add(wedding);
            _context.WeddingUsers.Add(new WeddingUser
            {
                WeddingId = wedding.Id,
                UserId = ownerUserId,
                Role = WeddingRole.Owner,
                JoinedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            return wedding;
        }

        public async Task<Wedding> GetByIdAsync(Guid id)
        {

            return await _context.Weddings.FirstOrDefaultAsync(w => w.Id == id);
        }

        public async Task<IEnumerable<Wedding>> GetAllAsync()
        {
            return await _context.Weddings.ToListAsync();
        }

        public async Task<IEnumerable<(Wedding Wedding, WeddingRole Role)>> GetAllByUserIdAsync(Guid userId)
        {
            var rows = await _context.WeddingUsers
                .Where(wu => wu.UserId == userId)
                .Include(wu => wu.Wedding)
                .Select(wu => new { wu.Wedding, wu.Role })
                .ToListAsync();

            return rows.Select(r => (r.Wedding, r.Role));
        }

        public async Task<Wedding> UpdateAsync(Wedding wedding)
        {
            _context.Weddings.Update(wedding);

            await _context.SaveChangesAsync();

            return wedding;
        }
        
        public async Task DeleteAsync(Wedding wedding)
        {
            _context.Weddings.Remove(wedding);
            
            await _context.SaveChangesAsync();
        }

    }
}