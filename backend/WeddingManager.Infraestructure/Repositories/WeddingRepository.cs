using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;
using WeddingManager.Application.Interfaces;
using WeddingManager.Infraestructure.Persistence;
using Microsoft.EntityFrameworkCore;


namespace WeddingManager.Infraestructure.Repositories
{
    /// <summary>
    /// EF Core repository for <see cref="Wedding"/> records and owner-scoped creation.
    /// </summary>
    public class WeddingRepository : IWeddingRepository
    {
        private readonly AppDbContext _context;

        public WeddingRepository(AppDbContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public async Task<Wedding> AddAsync(Wedding wedding)
        {
            _context.Weddings.Add(wedding);
            await _context.SaveChangesAsync();

            return wedding;
        }

        /// <inheritdoc />
        public async Task<Wedding> AddWithOwnerAsync(Wedding wedding, Guid ownerUserId)
        {
            // Persist wedding and creator's Owner membership in one SaveChanges transaction.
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

        /// <inheritdoc />
        public async Task<Wedding?> GetByIdAsync(Guid id)
        {

            return await _context.Weddings.FirstOrDefaultAsync(w => w.Id == id);
        }

        /// <inheritdoc />
        public async Task<Wedding?> GetByShareLinkCodeAsync(string code)
        {
            return await _context.Weddings.FirstOrDefaultAsync(w => w.ShareLinkCode == code);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<Wedding>> GetAllAsync()
        {
            return await _context.Weddings.ToListAsync();
        }

        /// <inheritdoc />
        public async Task<IEnumerable<(Wedding Wedding, WeddingRole Role)>> GetAllByUserIdAsync(Guid userId)
        {
            var rows = await _context.WeddingUsers
                .Where(wu => wu.UserId == userId)
                .Include(wu => wu.Wedding)
                .Select(wu => new { wu.Wedding, wu.Role })
                .ToListAsync();

            return rows.Select(r => (r.Wedding, r.Role));
        }

        /// <inheritdoc />
        public async Task<Wedding> UpdateAsync(Wedding wedding)
        {
            _context.Weddings.Update(wedding);

            await _context.SaveChangesAsync();

            return wedding;
        }
        
        /// <inheritdoc />
        public async Task DeleteAsync(Wedding wedding)
        {
            _context.Weddings.Remove(wedding);
            
            await _context.SaveChangesAsync();
        }

    }
}