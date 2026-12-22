using WeddingManager.Application.DTOs;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;
using WeddingManager.Domain.Security;

namespace WeddingManager.Application.Services
{
    /// <summary>
    /// Manages checklist tasks scoped to a wedding.
    /// </summary>
    public class WeddingTaskService
    {
        private readonly IWeddingTaskRepository _weddingTaskRepository;
        private readonly IWeddingRepository _weddingRepository;
        private readonly IWeddingUserRepository _weddingUserRepository;
        private readonly IRequestDiagnostics _diagnostics;

        public WeddingTaskService(
            IWeddingTaskRepository weddingTaskRepository,
            IWeddingRepository weddingRepository,
            IWeddingUserRepository weddingUserRepository,
            IRequestDiagnostics diagnostics)
        {
            _weddingTaskRepository = weddingTaskRepository;
            _weddingRepository = weddingRepository;
            _weddingUserRepository = weddingUserRepository;
            _diagnostics = diagnostics;
        }

        /// <summary>
        /// Creates a new task after verifying the target wedding exists and validating any assignees.
        /// </summary>
        public async Task<WeddingTask> CreateWeddingTaskAsync(
            Guid weddingId,
            Guid actorUserId,
            CreateWeddingTaskDto createWeddingTaskDto)
        {
            var wedding = await _weddingRepository.GetByIdAsync(weddingId);

            if (wedding == null)
            {
                throw new NotFoundException("Wedding not found.");
            }

            var requestedAssigneeIds = (createWeddingTaskDto.AssigneeUserIds ?? [])
                .Distinct()
                .ToList();

            if (requestedAssigneeIds.Count > 0)
            {
                var actor = await _weddingUserRepository.GetMembershipAsync(actorUserId, weddingId);
                if (actor == null ||
                    (!WeddingRolePermissions.HasPermission(actor.Role, WeddingPermission.AssignTasks) &&
                     requestedAssigneeIds.Any(uid => uid != actorUserId)))
                {
                    throw new ForbiddenException("Members can only assign tasks to themselves.");
                }

                await EnsureUsersAreWeddingMembersAsync(weddingId, requestedAssigneeIds);
            }

            var now = DateTime.UtcNow;
            var weddingTask = new WeddingTask
            {
                Id = Guid.NewGuid(),
                WeddingId = weddingId,
                Title = createWeddingTaskDto.Title,
                Description = createWeddingTaskDto.Description ?? "",
                DueDate = createWeddingTaskDto.DueDate
            };

            foreach (var userId in requestedAssigneeIds)
            {
                weddingTask.Assignees.Add(new WeddingTaskAssignee
                {
                    WeddingTaskId = weddingTask.Id,
                    UserId = userId,
                    AssignedAt = now
                });
            }

            return await ExecuteDatabaseOperationAsync(
                weddingTask.Id,
                weddingId,
                "CreateWeddingTask",
                "Persisting new wedding task.",
                () => _weddingTaskRepository.AddAsync(weddingTask));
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
        /// Updates a task's fields, completion state, and (when provided) assignees within <paramref name="weddingId"/>.
        /// </summary>
        public async Task<WeddingTask> UpdateWeddingTaskAsync(
            Guid id,
            Guid weddingId,
            Guid actorUserId,
            UpdateWeddingTaskDto updateWeddingTaskDto)
        {
            var weddingTask = await _weddingTaskRepository.GetByIdAsync(id, weddingId);

            if (weddingTask == null)
            {
                throw new NotFoundException("Wedding task not found.");
            }

            List<Guid>? requestedAssigneeIds = null;
            if (updateWeddingTaskDto.AssigneeUserIds != null)
            {
                requestedAssigneeIds = updateWeddingTaskDto.AssigneeUserIds
                    .Distinct()
                    .ToList();

                var currentIds = weddingTask.Assignees.Select(a => a.UserId).ToHashSet();
                var requestedSet = requestedAssigneeIds.ToHashSet();
                var added = requestedSet.Except(currentIds).ToList();
                var removed = currentIds.Except(requestedSet).ToList();

                if (added.Count > 0 || removed.Count > 0)
                {
                    var actor = await _weddingUserRepository.GetMembershipAsync(actorUserId, weddingId);
                    if (actor == null ||
                        (!WeddingRolePermissions.HasPermission(actor.Role, WeddingPermission.AssignTasks) &&
                         (added.Any(uid => uid != actorUserId) || removed.Any(uid => uid != actorUserId))))
                    {
                        throw new ForbiddenException("Members can only assign or unassign themselves.");
                    }
                }

                if (requestedAssigneeIds.Count > 0)
                {
                    await EnsureUsersAreWeddingMembersAsync(weddingId, requestedAssigneeIds);
                }
            }

            weddingTask.Title = updateWeddingTaskDto.Title;
            weddingTask.Description = updateWeddingTaskDto.Description ?? "";
            weddingTask.DueDate = updateWeddingTaskDto.DueDate;
            weddingTask.IsCompleted = updateWeddingTaskDto.IsCompleted;

            var changedFields = updateWeddingTaskDto.AssigneeUserIds != null
                ? new[]
                {
                    nameof(WeddingTask.Title),
                    nameof(WeddingTask.Description),
                    nameof(WeddingTask.DueDate),
                    nameof(WeddingTask.IsCompleted),
                    nameof(WeddingTask.Assignees)
                }
                : new[]
                {
                    nameof(WeddingTask.Title),
                    nameof(WeddingTask.Description),
                    nameof(WeddingTask.DueDate),
                    nameof(WeddingTask.IsCompleted)
                };

            return await ExecuteDatabaseOperationAsync(
                weddingTask.Id,
                weddingId,
                "UpdateWeddingTask",
                "Updating wedding task fields.",
                () => _weddingTaskRepository.UpdateWithAssigneesAsync(weddingTask, requestedAssigneeIds),
                changedFields: changedFields);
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

        private async Task EnsureUsersAreWeddingMembersAsync(
            Guid weddingId,
            IReadOnlyCollection<Guid> userIds)
        {
            var members = await _weddingUserRepository.GetMembersByWeddingIdAsync(weddingId);
            var memberIds = members.Select(m => m.UserId).ToHashSet();

            if (userIds.Any(uid => !memberIds.Contains(uid)))
            {
                throw new ValidationException("One or more assigned users are not members of this wedding.");
            }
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
