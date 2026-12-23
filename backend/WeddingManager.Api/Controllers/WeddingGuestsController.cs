using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;

namespace WeddingManager.Api.Controllers;

/// <summary>
/// Authenticated endpoints for managing wedding guest groups, custom fields, and attendance settings.
/// </summary>
[Authorize]
[ApiController]
[Route("api/weddings/{weddingId:guid}/guests")]
public class WeddingGuestsController : ControllerBase
{
    private readonly GuestAttendanceService _guestService;

    public WeddingGuestsController(GuestAttendanceService guestService)
    {
        _guestService = guestService;
    }

    [HttpGet]
    [Authorize(Policy = WeddingPolicies.ViewGuests)]
    public async Task<IActionResult> GetWorkspace(Guid weddingId)
    {
        var workspace = await _guestService.GetWorkspaceAsync(weddingId);
        return Ok(workspace);
    }

    [HttpPost("groups")]
    [Authorize(Policy = WeddingPolicies.ManageGuests)]
    public async Task<IActionResult> CreateGroup(Guid weddingId, [FromBody] CreateGuestGroupDto dto)
    {
        var created = await _guestService.CreateGroupAsync(weddingId, dto);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("groups/{groupId:guid}")]
    [Authorize(Policy = WeddingPolicies.ManageGuests)]
    public async Task<IActionResult> UpdateGroup(Guid weddingId, Guid groupId, [FromBody] UpdateGuestGroupDto dto)
    {
        var updated = await _guestService.UpdateGroupAsync(weddingId, groupId, dto);
        return Ok(updated);
    }

    [HttpDelete("groups/{groupId:guid}")]
    [Authorize(Policy = WeddingPolicies.ManageGuests)]
    public async Task<IActionResult> DeleteGroup(Guid weddingId, Guid groupId)
    {
        await _guestService.DeleteGroupAsync(weddingId, groupId);
        return NoContent();
    }

    [HttpPost("groups/{groupId:guid}/rotate-code")]
    [Authorize(Policy = WeddingPolicies.ManageGuests)]
    public async Task<IActionResult> RotateConfirmCode(Guid weddingId, Guid groupId)
    {
        var updated = await _guestService.RotateConfirmCodeAsync(weddingId, groupId);
        return Ok(updated);
    }

    [HttpPatch("groups/{groupId:guid}/sent")]
    [Authorize(Policy = WeddingPolicies.ManageGuests)]
    public async Task<IActionResult> SetInviteSent(Guid weddingId, Guid groupId, [FromBody] SetInviteSentDto dto)
    {
        var updated = await _guestService.SetInviteSentAsync(weddingId, groupId, dto);
        return Ok(updated);
    }

    [HttpPatch("groups/{groupId:guid}/guests/{guestId:guid}/status")]
    [Authorize(Policy = WeddingPolicies.ManageGuests)]
    public async Task<IActionResult> UpdateGuestStatus(
        Guid weddingId,
        Guid groupId,
        Guid guestId,
        [FromBody] UpdateGuestStatusDto dto)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdClaim, out var actorUserId))
        {
            return Unauthorized();
        }

        var updated = await _guestService.UpdateGuestStatusManuallyAsync(weddingId, groupId, guestId, actorUserId, dto);
        return Ok(updated);
    }

    [HttpGet("settings")]
    [Authorize(Policy = WeddingPolicies.ViewGuests)]
    public async Task<IActionResult> GetSettings(Guid weddingId)
    {
        var settings = await _guestService.GetSettingsAsync(weddingId);
        return Ok(settings);
    }

    [HttpPut("settings")]
    [Authorize(Policy = WeddingPolicies.ManageGuests)]
    public async Task<IActionResult> UpdateSettings(Guid weddingId, [FromBody] UpdateAttendanceSettingsDto dto)
    {
        var settings = await _guestService.UpdateSettingsAsync(weddingId, dto);
        return Ok(settings);
    }

    [HttpPost("custom-fields")]
    [Authorize(Policy = WeddingPolicies.ManageGuests)]
    public async Task<IActionResult> CreateCustomField(Guid weddingId, [FromBody] CreateGuestCustomFieldDto dto)
    {
        var created = await _guestService.CreateCustomFieldAsync(weddingId, dto);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("custom-fields/{fieldId:guid}")]
    [Authorize(Policy = WeddingPolicies.ManageGuests)]
    public async Task<IActionResult> UpdateCustomField(Guid weddingId, Guid fieldId, [FromBody] UpdateGuestCustomFieldDto dto)
    {
        var updated = await _guestService.UpdateCustomFieldAsync(weddingId, fieldId, dto);
        return Ok(updated);
    }

    [HttpDelete("custom-fields/{fieldId:guid}")]
    [Authorize(Policy = WeddingPolicies.ManageGuests)]
    public async Task<IActionResult> DeleteCustomField(Guid weddingId, Guid fieldId)
    {
        await _guestService.DeleteCustomFieldAsync(weddingId, fieldId);
        return NoContent();
    }
}
