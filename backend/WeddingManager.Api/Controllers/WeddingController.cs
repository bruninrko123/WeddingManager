using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;


namespace WeddingManager.Api.Controllers
{
    /// <summary>
    /// CRUD endpoints for weddings scoped to the authenticated user's memberships.
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class WeddingController : ControllerBase
    {
        private readonly WeddingService _weddingService;

        public WeddingController(WeddingService weddingService)
        {
            _weddingService = weddingService;
        }

        /// <summary>
        /// Creates a new wedding and assigns the caller as its <see cref="Domain.Enums.WeddingRole.Owner"/>.
        /// </summary>
        [HttpPost("CreateWedding")]
        public async Task<IActionResult> CreateWedding(CreateWeddingDto createWeddingDto)
        {
            if (!TryGetUserId(out var userId))
            {
                return Unauthorized();
            }

            var id = await _weddingService.CreateWeddingAsync(createWeddingDto, userId);

            return CreatedAtAction(nameof(GetWeddingById), new { id }, new { id });
        }

        /// <summary>
        /// Retrieves a wedding by ID along with the caller's role (requires <see cref="WeddingPolicies.ViewWedding"/>).
        /// </summary>
        [HttpGet("GetWeddingById/{id}")]
        [Authorize(Policy = WeddingPolicies.ViewWedding)]
        public async Task<IActionResult> GetWeddingById(Guid id)
        {
            if (!TryGetUserId(out var userId))
            {
                return Unauthorized();
            }

            try
            {
                var wedding = await _weddingService.GetWeddingWithRoleAsync(id, userId);

                if (wedding == null)
                {
                    return NotFound();
                }

                return Ok(wedding);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while retrieving the wedding: {ex.Message}");
            }
        }

        /// <summary>
        /// Lists all weddings the authenticated user belongs to.
        /// </summary>
        [HttpGet("GetAllWeddings")]
        public async Task<IActionResult> GetAllWeddings()
        {
            if (!TryGetUserId(out var userId))
            {
                return Unauthorized();
            }

            try
            {
                var response = await _weddingService.GetAllWeddingsForUserAsync(userId);
                return Ok(response);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while retrieving weddings: {ex.Message}");
            }
        }

        /// <summary>
        /// Updates wedding details (requires <see cref="WeddingPolicies.EditWeddingDetails"/>).
        /// </summary>
        [HttpPut("UpdateWedding/{id}")]
        [Authorize(Policy = WeddingPolicies.EditWeddingDetails)]
        public async Task<IActionResult> UpdateWedding(Guid id, UpdateWeddingDto updateWeddingDto)
        {
            try
            {
                await _weddingService.UpdateWeddingAsync(id, updateWeddingDto);
                return Ok();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while updating the wedding: {ex.Message}");
            }
        }

        /// <summary>
        /// Permanently deletes a wedding (requires <see cref="WeddingPolicies.DeleteWedding"/>).
        /// </summary>
        [HttpDelete("DeleteWedding/{id}")]
        [Authorize(Policy = WeddingPolicies.DeleteWedding)]
        public async Task<IActionResult> DeleteWedding(Guid id)
        {
            try
            {
                await _weddingService.DeleteWeddingAsync(id);
                return NoContent();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while deleting the wedding: {ex.Message}");
            }
        }

        private bool TryGetUserId(out Guid userId)
        {
            var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out userId);
        }
    }
}