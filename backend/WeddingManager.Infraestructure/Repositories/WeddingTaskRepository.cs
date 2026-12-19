using WeddingManager.Domain.Entities;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Interfaces;
using WeddingManager.Infraestructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace WeddingManager.Infraestructure.Repositories
{
    /// <summary>
    /// EF Core repository for <see cref="WeddingTask"/> checklist items.
    /// </summary>
    public class WeddingTaskRepository: IWeddingTaskRepository
    {
        private readonly AppDbContext _context;

        public WeddingTaskRepository(AppDbContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public async Task<WeddingTask> AddAsync(WeddingTask weddingTask)
        {
            _context.WeddingTasks.Add(weddingTask);
            await _context.SaveChangesAsync();

            return weddingTask;
        }

        /// <inheritdoc />
        public async Task<IEnumerable<WeddingTask>> GetTasksByWeddingIdAsync(Guid weddingId)
        {
            return await _context.WeddingTasks
                .AsNoTracking()
                .Where(w => w.WeddingId == weddingId)
                .Select(w => new WeddingTask
                {
                    Id = w.Id,
                    Title = w.Title,
                    Description = w.Description,
                    DueDate = w.DueDate,
                    IsCompleted = w.IsCompleted,
                    WeddingId = w.WeddingId
                })
                .ToListAsync();
        }

        /// <inheritdoc />
        public async Task<WeddingTask?> GetByIdAsync(Guid id, Guid weddingId)
        {
            return await _context.WeddingTasks
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == id && t.WeddingId == weddingId);
        }

        /// <inheritdoc />
        public async Task<WeddingTask> UpdateAsync(WeddingTask weddingTask)
        {
            _context.WeddingTasks.Update(weddingTask);
            await _context.SaveChangesAsync();
            return weddingTask;
        }

        /// <inheritdoc />
        public async Task<Guid> DeleteAsync(Guid id, Guid weddingId)
        {
            var weddingTask = await _context.WeddingTasks
                .FirstOrDefaultAsync(t => t.Id == id && t.WeddingId == weddingId);
            if (weddingTask == null)
            {
                throw new NotFoundException("Wedding task not found.");
            }

            _context.WeddingTasks.Remove(weddingTask);

            await _context.SaveChangesAsync();
            return id;
        }
        


    }
}