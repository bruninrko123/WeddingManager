using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;

namespace WeddingManager.Api.Controllers;

/// <summary>
/// Public invitation preview and authenticated email-locked invitation acceptance under <c>api/invitations</c>.
/// </summary>
[ApiController]
[Route("api/invitations")]
public class InvitationController : ControllerBase
{
    private readonly WeddingInvitationService _invitationService;

    public InvitationController(WeddingInvitationService invitationService)
    {
        _invitationService = invitationService;
    }

    /// <summary>
    /// Returns invitation metadata and whether the invited email already has a WedPilot account.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("preview")]
    public async Task<IActionResult> Preview([FromQuery] string token)
    {
        try
        {
            var preview = await _invitationService.PreviewInvitationAsync(token);
            return Ok(preview);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
    }

    /// <summary>
    /// Accepts a pending invitation for the authenticated user, strictly matching their email address.
    /// </summary>
    [Authorize]
    [HttpPost("accept")]
    public async Task<IActionResult> Accept([FromBody] AcceptInvitationRequestDto dto)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdValue, out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var result = await _invitationService.AcceptInvitationAsync(dto?.Token ?? string.Empty, userId);
            return Ok(result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }
}
