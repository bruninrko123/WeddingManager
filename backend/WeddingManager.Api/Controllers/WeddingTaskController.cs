using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Services;
using WeddingManager.Domain.Entities;

namespace WeddingManager.Api.Controllers
{
    /// <summary>
    /// Checklist task endpoints scoped to a wedding under <c>api/weddings/{weddingId}/tasks</c>.
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/weddings/{weddingId}/tasks")]
    public class WeddingTaskController : ControllerBase
    {
        private readonly WeddingTaskService _weddingTaskService;

        public WeddingTaskController(WeddingTaskService weddingTaskService)
        {
            _weddingTaskService = weddingTaskService;
        }

        /// <summary>
        /// Lists all tasks for a wedding (requires <see cref="WeddingPolicies.ViewWedding"/>).
        /// </summary>
        [HttpGet]
        [Authorize(Policy = WeddingPolicies.ViewWedding)]
        public async Task<IActionResult> GetTasksByWeddingId(Guid weddingId)
        {
            var tasks = await _weddingTaskService.GetTasksByWeddingIdAsync(weddingId);
            return Ok(tasks.Select(MapToDto));
        }

        /// <summary>
        /// Creates a new task in a wedding (requires <see cref="WeddingPolicies.ManageTasks"/>).
        /// </summary>
        [HttpPost]
        [Authorize(Policy = WeddingPolicies.ManageTasks)]
        public async Task<IActionResult> CreateWeddingTask(Guid weddingId, [FromBody] CreateWeddingTaskDto createWeddingTaskDto)
        {
            if (!TryGetUserId(out var actorUserId))
            {
                return Unauthorized();
            }

            var weddingTask = await _weddingTaskService.CreateWeddingTaskAsync(weddingId, actorUserId, createWeddingTaskDto);
            return Ok(MapToDto(weddingTask));
        }

        /// <summary>
        /// Retrieves a single task by ID (requires <see cref="WeddingPolicies.ViewWedding"/>).
        /// </summary>
        [HttpGet("{taskId:guid}")]
        [Authorize(Policy = WeddingPolicies.ViewWedding)]
        public async Task<IActionResult> GetSingleTaskByWeddingId(Guid weddingId, Guid taskId)
        {
            var task = await _weddingTaskService.GetSingleWeddingTaskByIdAsync(taskId, weddingId);

            if (task == null)
            {
                return NotFound();
            }

            return Ok(MapToDto(task));
        }

        /// <summary>
        /// Updates task fields or completion status (requires <see cref="WeddingPolicies.ManageTasks"/>).
        /// </summary>
        [HttpPut("{taskId:guid}")]
        [Authorize(Policy = WeddingPolicies.ManageTasks)]
        public async Task<IActionResult> UpdateWeddingTask(Guid weddingId, Guid taskId, [FromBody] UpdateWeddingTaskDto updateWeddingTaskDto)
        {
            if (!TryGetUserId(out var actorUserId))
            {
                return Unauthorized();
            }

            var updatedTask = await _weddingTaskService.UpdateWeddingTaskAsync(taskId, weddingId, actorUserId, updateWeddingTaskDto);
            return Ok(MapToDto(updatedTask));
        }

        /// <summary>
        /// Permanently deletes a task (requires <see cref="WeddingPolicies.DeleteTasks"/>).
        /// </summary>
        [HttpDelete("{taskId:guid}")]
        [Authorize(Policy = WeddingPolicies.DeleteTasks)]
        public async Task<IActionResult> DeleteWeddingTask(Guid weddingId, Guid taskId)
        {
            if (weddingId == Guid.Empty || taskId == Guid.Empty)
            {
                throw new ValidationException("Invalid weddingId or taskId.");
            }

            var deletedTaskId = await _weddingTaskService.DeleteWeddingTaskAsync(taskId, weddingId);
            return Ok(deletedTaskId);
        }

        private bool TryGetUserId(out Guid userId)
        {
            var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out userId);
        }

        private static TaskResponseDto MapToDto(WeddingTask task)
        {
            return new TaskResponseDto
            {
                Id = task.Id,
                Title = task.Title,
                Description = task.Description,
                DueDate = task.DueDate,
                IsCompleted = task.IsCompleted,
                WeddingId = task.WeddingId,
                Assignees = (task.Assignees ?? [])
                    .OrderBy(a => a.AssignedAt)
                    .Select(a => new TaskAssigneeDto
                    {
                        UserId = a.UserId,
                        Name = a.User?.Name ?? string.Empty,
                        HasProfileImage = !string.IsNullOrWhiteSpace(a.User?.ProfileImageKey)
                    })
                    .ToList()
            };
        }
    }
}
