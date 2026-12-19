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
        var preview = await _invitationService.PreviewInvitationAsync(token);
        return Ok(preview);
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

        var result = await _invitationService.AcceptInvitationAsync(dto?.Token ?? string.Empty, userId);
        return Ok(result);
    }
}
