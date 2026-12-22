using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces
{
    /// <summary>
    /// Persistence operations for wedding checklist tasks.
    /// </summary>
    public interface IWeddingTaskRepository
    {
        /// <summary>
        /// Persists a new wedding task.
        /// </summary>
        Task<WeddingTask> AddAsync(WeddingTask weddingTask);

        /// <summary>
        /// Lists all tasks belonging to a wedding.
        /// </summary>
        Task<IEnumerable<WeddingTask>> GetTasksByWeddingIdAsync(Guid weddingId);

        /// <summary>
        /// Finds a task scoped to <paramref name="weddingId"/>.
        /// </summary>
        Task<WeddingTask?> GetByIdAsync(Guid id, Guid weddingId);

        /// <summary>
        /// Updates an existing task.
        /// </summary>
        Task<WeddingTask> UpdateAsync(WeddingTask weddingTask);

        /// <summary>
        /// Updates an existing task and optionally replaces its assignees when
        /// <paramref name="assigneeUserIds"/> is non-null.
        /// </summary>
        Task<WeddingTask> UpdateWithAssigneesAsync(WeddingTask updatedTask, IReadOnlyCollection<Guid>? assigneeUserIds);

        /// <summary>
        /// Removes all task assignments for <paramref name="userId"/> within <paramref name="weddingId"/>.
        /// </summary>
        Task RemoveUserFromWeddingTasksAsync(Guid weddingId, Guid userId);

        /// <summary>
        /// Deletes a task scoped to <paramref name="weddingId"/> and returns its ID.
        /// </summary>
        Task<Guid> DeleteAsync(Guid id, Guid weddingId);
    }
}