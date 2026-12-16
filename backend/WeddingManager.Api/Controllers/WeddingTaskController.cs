using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;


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
            try
            {


                var tasks = await _weddingTaskService.GetTasksByWeddingIdAsync(weddingId);

                var response = tasks.Select(t => new TaskResponseDto
                {
                    Id = t.Id,
                    Title = t.Title,
                    Description = t.Description,
                    DueDate = t.DueDate,
                    IsCompleted = t.IsCompleted,
                    WeddingId = t.WeddingId
                });

                return Ok(response);
            } catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while retrieving tasks (GetTasksByWeddingId endpoint) : {ex.Message}");
            }
        }

        /// <summary>
        /// Creates a new task in a wedding (requires <see cref="WeddingPolicies.ManageTasks"/>).
        /// </summary>
        [HttpPost]
        [Authorize(Policy = WeddingPolicies.ManageTasks)]
        public async Task<IActionResult> CreateWeddingTask(Guid weddingId, [FromBody] CreateWeddingTaskDto createWeddingTaskDto)
        {
            try
            {
                var weddingTask = await _weddingTaskService.CreateWeddingTaskAsync(weddingId, createWeddingTaskDto);

                return Ok(new TaskResponseDto
                {
                    Id = weddingTask.Id,
                    Title = weddingTask.Title,
                    Description = weddingTask.Description,
                    DueDate = weddingTask.DueDate,
                    IsCompleted = weddingTask.IsCompleted,
                    WeddingId = weddingTask.WeddingId
                });
            }

            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while creating the wedding task: {ex.Message}");
            }


        }

        /// <summary>
        /// Retrieves a single task by ID (requires <see cref="WeddingPolicies.ViewWedding"/>).
        /// </summary>
        [HttpGet("{taskId:guid}")]
        [Authorize(Policy = WeddingPolicies.ViewWedding)]
        public async Task<IActionResult> GetSingleTaskByWeddingId(Guid weddingId, Guid taskId)
        {
            try
            {


                var task = await _weddingTaskService.GetSingleWeddingTaskByIdAsync(taskId, weddingId);

                if (task == null)
                {
                    return NotFound();
                }

                return Ok(new TaskResponseDto
                {
                    Id = task.Id,
                    Title = task.Title,
                    Description = task.Description,
                    DueDate = task.DueDate,
                    IsCompleted = task.IsCompleted,
                    WeddingId = task.WeddingId
                });
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while retrieving the task: {ex.Message}");
            }
            
        }

        /// <summary>
        /// Updates task fields or completion status (requires <see cref="WeddingPolicies.ManageTasks"/>).
        /// </summary>
        [HttpPut("{taskId:guid}")]
        [Authorize(Policy = WeddingPolicies.ManageTasks)]
        public async Task<IActionResult> UpdateWeddingTask(Guid weddingId, Guid taskId, [FromBody] UpdateWeddingTaskDto updateWeddingTaskDto)
        {
            try
            {
                var updatedTask = await _weddingTaskService.UpdateWeddingTaskAsync(taskId, weddingId, updateWeddingTaskDto);

                return Ok(new TaskResponseDto
                {
                    Id = updatedTask.Id,
                    Title = updatedTask.Title,
                    Description = updatedTask.Description,
                    DueDate = updatedTask.DueDate,
                    IsCompleted = updatedTask.IsCompleted,
                    WeddingId = updatedTask.WeddingId
                });
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while updating the wedding task: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Permanently deletes a task (requires <see cref="WeddingPolicies.DeleteTasks"/>).
        /// </summary>
        [HttpDelete("{taskId:guid}")]
        [Authorize(Policy = WeddingPolicies.DeleteTasks)]
        public async Task<IActionResult> DeleteWeddingTask(Guid weddingId, Guid taskId)
        {
            try

            {   
                if (weddingId == Guid.Empty || taskId == Guid.Empty)
                {
                    return BadRequest("Invalid weddingId or taskId.");
                }
                var deletedTaskId = await _weddingTaskService.DeleteWeddingTaskAsync(taskId, weddingId);

                return Ok(deletedTaskId);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch(Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while deleting the wedding task: {ex.Message}");
            }
        }

    }
}