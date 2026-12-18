using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;

namespace WeddingManager.Api.Controllers;

/// <summary>
/// Manages email-locked wedding invitations under <c>api/weddings/{weddingId}/invitations</c>.
/// </summary>
[Authorize]
[ApiController]
[Route("api/weddings/{weddingId:guid}/invitations")]
[Authorize(Policy = WeddingPolicies.ManageMembers)]
public class WeddingInvitationController : ControllerBase
{
    private readonly WeddingInvitationService _invitationService;

    public WeddingInvitationController(WeddingInvitationService invitationService)
    {
        _invitationService = invitationService;
    }

    /// <summary>
    /// Lists active, unexpired pending invitations for a wedding.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetPending([FromRoute] Guid weddingId)
    {
        var invitations = await _invitationService.GetPendingInvitationsAsync(weddingId);
        return Ok(invitations);
    }

    /// <summary>
    /// Creates an email-locked invitation, sends the invite email, and returns a copyable link.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromRoute] Guid weddingId,
        [FromBody] CreateWeddingInvitationDto dto,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var actorUserId))
        {
            return Unauthorized();
        }

        try
        {
            var invitation = await _invitationService.CreateInvitationAsync(weddingId, actorUserId, dto, cancellationToken);
            return Ok(invitation);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    /// <summary>
    /// Rotates a pending invitation's token, extends expiry, and resends the invite email.
    /// </summary>
    [HttpPost("{invitationId:guid}/resend")]
    public async Task<IActionResult> Resend(
        [FromRoute] Guid weddingId,
        [FromRoute] Guid invitationId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var actorUserId))
        {
            return Unauthorized();
        }

        try
        {
            var invitation = await _invitationService.ResendInvitationAsync(weddingId, invitationId, actorUserId, cancellationToken);
            return Ok(invitation);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    /// <summary>
    /// Revokes a pending invitation so it can no longer be accepted.
    /// </summary>
    [HttpDelete("{invitationId:guid}")]
    public async Task<IActionResult> Revoke([FromRoute] Guid weddingId, [FromRoute] Guid invitationId)
    {
        if (!TryGetUserId(out var actorUserId))
        {
            return Unauthorized();
        }

        try
        {
            await _invitationService.RevokeInvitationAsync(weddingId, invitationId, actorUserId);
            return NoContent();
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    private bool TryGetUserId(out Guid userId)
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out userId);
    }
}
