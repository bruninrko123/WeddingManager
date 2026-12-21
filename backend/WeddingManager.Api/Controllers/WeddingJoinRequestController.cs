using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;

namespace WeddingManager.Api.Controllers;

/// <summary>
/// Manages owner-only approval of join requests under <c>api/weddings/{weddingId}/join-requests</c>.
/// </summary>
[Authorize]
[ApiController]
[Route("api/weddings/{weddingId:guid}/join-requests")]
[Authorize(Policy = WeddingPolicies.ManageMembers)]
public class WeddingJoinRequestController : ControllerBase
{
    private readonly WeddingJoinLinkService _joinLinkService;

    public WeddingJoinRequestController(WeddingJoinLinkService joinLinkService)
    {
        _joinLinkService = joinLinkService;
    }

    /// <summary>
    /// Lists pending join requests for a wedding (Owner only).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetPending([FromRoute] Guid weddingId)
    {
        if (!TryGetUserId(out var actorUserId))
        {
            return Unauthorized();
        }

        var requests = await _joinLinkService.GetPendingJoinRequestsAsync(weddingId, actorUserId);
        return Ok(requests);
    }

    /// <summary>
    /// Approves a pending join request and creates a membership with the chosen role (Owner only).
    /// </summary>
    [HttpPost("{requestId:guid}/approve")]
    public async Task<IActionResult> Approve(
        [FromRoute] Guid weddingId,
        [FromRoute] Guid requestId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ApproveJoinRequestDto? dto)
    {
        if (!TryGetUserId(out var actorUserId))
        {
            return Unauthorized();
        }

        var member = await _joinLinkService.ApproveJoinRequestAsync(weddingId, requestId, actorUserId, dto);
        return Ok(member);
    }

    /// <summary>
    /// Rejects a pending join request without granting any wedding access (Owner only).
    /// </summary>
    [HttpPost("{requestId:guid}/reject")]
    public async Task<IActionResult> Reject([FromRoute] Guid weddingId, [FromRoute] Guid requestId)
    {
        if (!TryGetUserId(out var actorUserId))
        {
            return Unauthorized();
        }

        await _joinLinkService.RejectJoinRequestAsync(weddingId, requestId, actorUserId);
        return NoContent();
    }

    private bool TryGetUserId(out Guid userId)
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out userId);
    }
}
