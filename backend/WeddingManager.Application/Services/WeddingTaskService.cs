using WeddingManager.Domain.Entities;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.DTOs;

namespace WeddingManager.Application.Services
{
    /// <summary>
    /// Manages checklist tasks scoped to a wedding.
    /// </summary>
    public class WeddingTaskService
    {
        private readonly IWeddingTaskRepository _weddingTaskRepository;
        private readonly IWeddingRepository _weddingRepository;
        private readonly IRequestDiagnostics _diagnostics;

        public WeddingTaskService(
            IWeddingTaskRepository weddingTaskRepository,
            IWeddingRepository weddingRepository,
            IRequestDiagnostics diagnostics)
        {
            _weddingTaskRepository = weddingTaskRepository;
            _weddingRepository = weddingRepository;
            _diagnostics = diagnostics;
        }

        /// <summary>
        /// Creates a new task after verifying the target wedding exists.
        /// </summary>
        public async Task<WeddingTask> CreateWeddingTaskAsync(Guid weddingId, CreateWeddingTaskDto createWeddingTaskDto)
        {
            var wedding = await _weddingRepository.GetByIdAsync(weddingId);

            if (wedding == null)
            {
                throw new NotFoundException("Wedding not found.");
            }

            var weddingTask = new WeddingTask
            {
                Id = Guid.NewGuid(),
                WeddingId = weddingId,
                Title = createWeddingTaskDto.Title,
                Description = createWeddingTaskDto.Description ?? "",
                DueDate = createWeddingTaskDto.DueDate
            };

            await ExecuteDatabaseOperationAsync(
                weddingTask.Id,
                weddingId,
                "CreateWeddingTask",
                "Persisting new wedding task.",
                () => _weddingTaskRepository.AddAsync(weddingTask));
            return weddingTask;
        }

        /// <summary>
        /// Lists all tasks belonging to <paramref name="weddingId"/>.
        /// </summary>
        public async Task<IEnumerable<WeddingTask>> GetTasksByWeddingIdAsync(Guid weddingId)
        {
            return await _weddingTaskRepository.GetTasksByWeddingIdAsync(weddingId);
        }

        /// <summary>
        /// Retrieves a single task scoped to <paramref name="weddingId"/>.
        /// </summary>
        public async Task<WeddingTask?> GetSingleWeddingTaskByIdAsync(Guid id, Guid weddingId)
        {
            return await _weddingTaskRepository.GetByIdAsync(id, weddingId);
        }

        /// <summary>
        /// Updates a task's fields and completion state within <paramref name="weddingId"/>.
        /// </summary>
        public async Task<WeddingTask> UpdateWeddingTaskAsync(Guid id, Guid weddingId, UpdateWeddingTaskDto updateWeddingTaskDto)
        {
            var weddingTask = await _weddingTaskRepository.GetByIdAsync(id, weddingId);

            if (weddingTask == null)
            {
                throw new NotFoundException("Wedding task not found.");
            }

            weddingTask.Title = updateWeddingTaskDto.Title;
            weddingTask.Description = updateWeddingTaskDto.Description ?? "";
            weddingTask.DueDate = updateWeddingTaskDto.DueDate;
            weddingTask.IsCompleted = updateWeddingTaskDto.IsCompleted;

            return await ExecuteDatabaseOperationAsync(
                weddingTask.Id,
                weddingId,
                "UpdateWeddingTask",
                "Updating wedding task fields.",
                () => _weddingTaskRepository.UpdateAsync(weddingTask),
                changedFields: new[]
                {
                    nameof(WeddingTask.Title),
                    nameof(WeddingTask.Description),
                    nameof(WeddingTask.DueDate),
                    nameof(WeddingTask.IsCompleted)
                });
        }

        /// <summary>
        /// Permanently deletes a task scoped to <paramref name="weddingId"/>.
        /// </summary>
        public async Task<Guid> DeleteWeddingTaskAsync(Guid id, Guid weddingId)
        {
            return await ExecuteDatabaseOperationAsync(
                id,
                weddingId,
                "DeleteWeddingTask",
                "Deleting wedding task.",
                () => _weddingTaskRepository.DeleteAsync(id, weddingId));
        }

        private async Task<T> ExecuteDatabaseOperationAsync<T>(
            Guid taskId,
            Guid weddingId,
            string operation,
            string description,
            Func<Task<T>> action,
            string[]? changedFields = null)
        {
            _diagnostics.Record(
                "DatabaseSaveStarted",
                description,
                new
                {
                    entity = "WeddingTask",
                    entityId = taskId,
                    weddingId,
                    operation,
                    changedFields,
                    transactionStatus = "Pending"
                });

            try
            {
                var result = await action();
                _diagnostics.Record(
                    "DatabaseSaveCompleted",
                    $"{operation} committed.",
                    new
                    {
                        entity = "WeddingTask",
                        entityId = taskId,
                        weddingId,
                        operation,
                        changedFields,
                        transactionStatus = "Committed"
                    });
                return result;
            }
            catch (Exception ex)
            {
                _diagnostics.Record(
                    "DatabaseSaveFailed",
                    $"{operation} failed.",
                    new
                    {
                        entity = "WeddingTask",
                        entityId = taskId,
                        weddingId,
                        operation,
                        changedFields,
                        transactionStatus = "RolledBack",
                        exceptionType = ex.GetType().Name
                    });
                throw;
            }
        }
        

    }
}