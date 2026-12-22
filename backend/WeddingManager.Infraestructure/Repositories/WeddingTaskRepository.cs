using Microsoft.EntityFrameworkCore;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Entities;
using WeddingManager.Infraestructure.Persistence;

namespace WeddingManager.Infraestructure.Repositories
{
    /// <summary>
    /// EF Core repository for <see cref="WeddingTask"/> checklist items.
    /// </summary>
    public class WeddingTaskRepository : IWeddingTaskRepository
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

            return await _context.WeddingTasks
                .AsNoTracking()
                .Include(t => t.Assignees.OrderBy(a => a.AssignedAt))
                    .ThenInclude(a => a.User)
                .FirstAsync(t => t.Id == weddingTask.Id);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<WeddingTask>> GetTasksByWeddingIdAsync(Guid weddingId)
        {
            return await _context.WeddingTasks
                .AsNoTracking()
                .Where(t => t.WeddingId == weddingId)
                .Include(t => t.Assignees.OrderBy(a => a.AssignedAt))
                    .ThenInclude(a => a.User)
                .ToListAsync();
        }

        /// <inheritdoc />
        public async Task<WeddingTask?> GetByIdAsync(Guid id, Guid weddingId)
        {
            return await _context.WeddingTasks
                .AsNoTracking()
                .Include(t => t.Assignees.OrderBy(a => a.AssignedAt))
                    .ThenInclude(a => a.User)
                .FirstOrDefaultAsync(t => t.Id == id && t.WeddingId == weddingId);
        }

        /// <inheritdoc />
        public Task<WeddingTask> UpdateAsync(WeddingTask weddingTask)
        {
            return UpdateWithAssigneesAsync(weddingTask, null);
        }

        /// <inheritdoc />
        public async Task<WeddingTask> UpdateWithAssigneesAsync(
            WeddingTask updatedTask,
            IReadOnlyCollection<Guid>? assigneeUserIds)
        {
            var existing = await _context.WeddingTasks
                .Include(t => t.Assignees)
                .FirstOrDefaultAsync(t => t.Id == updatedTask.Id && t.WeddingId == updatedTask.WeddingId);

            if (existing == null)
            {
                throw new NotFoundException("Wedding task not found.");
            }

            existing.Title = updatedTask.Title;
            existing.Description = updatedTask.Description;
            existing.DueDate = updatedTask.DueDate;
            existing.IsCompleted = updatedTask.IsCompleted;

            if (assigneeUserIds != null)
            {
                var distinctRequested = assigneeUserIds.Distinct().ToList();
                var targetSet = distinctRequested.ToHashSet();

                var toRemove = existing.Assignees
                    .Where(a => !targetSet.Contains(a.UserId))
                    .ToList();

                if (toRemove.Count > 0)
                {
                    _context.WeddingTaskAssignees.RemoveRange(toRemove);
                    foreach (var row in toRemove)
                    {
                        existing.Assignees.Remove(row);
                    }
                }

                var existingIds = existing.Assignees.Select(a => a.UserId).ToHashSet();
                var now = DateTime.UtcNow;
                foreach (var userId in distinctRequested)
                {
                    if (!existingIds.Contains(userId))
                    {
                        existing.Assignees.Add(new WeddingTaskAssignee
                        {
                            WeddingTaskId = existing.Id,
                            UserId = userId,
                            AssignedAt = now
                        });
                    }
                }
            }

            await _context.SaveChangesAsync();

            return await _context.WeddingTasks
                .AsNoTracking()
                .Include(t => t.Assignees.OrderBy(a => a.AssignedAt))
                    .ThenInclude(a => a.User)
                .FirstAsync(t => t.Id == existing.Id && t.WeddingId == existing.WeddingId);
        }

        /// <inheritdoc />
        public async Task RemoveUserFromWeddingTasksAsync(Guid weddingId, Guid userId)
        {
            var assignments = await _context.WeddingTaskAssignees
                .Where(a => a.UserId == userId && a.WeddingTask.WeddingId == weddingId)
                .ToListAsync();

            if (assignments.Count == 0)
            {
                return;
            }

            _context.WeddingTaskAssignees.RemoveRange(assignments);
            await _context.SaveChangesAsync();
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
