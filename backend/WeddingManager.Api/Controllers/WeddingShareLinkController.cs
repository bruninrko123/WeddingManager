using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;

namespace WeddingManager.Api.Controllers;

/// <summary>
/// Manages a wedding's reusable shareable invite link under <c>api/weddings/{weddingId}/share-link</c> (Owner only).
/// </summary>
[Authorize]
[ApiController]
[Route("api/weddings/{weddingId:guid}/share-link")]
[Authorize(Policy = WeddingPolicies.ManageMembers)]
public class WeddingShareLinkController : ControllerBase
{
    private readonly WeddingJoinLinkService _joinLinkService;

    public WeddingShareLinkController(WeddingJoinLinkService joinLinkService)
    {
        _joinLinkService = joinLinkService;
    }

    /// <summary>
    /// Returns the current shareable invite link status and copyable URL if enabled.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Get([FromRoute] Guid weddingId)
    {
        if (!TryGetUserId(out var actorUserId))
        {
            return Unauthorized();
        }

        var link = await _joinLinkService.GetShareLinkAsync(weddingId, actorUserId);
        return Ok(link);
    }

    /// <summary>
    /// Enables or rotates the shareable invite link code.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> EnableOrRotate([FromRoute] Guid weddingId)
    {
        if (!TryGetUserId(out var actorUserId))
        {
            return Unauthorized();
        }

        var link = await _joinLinkService.EnableOrRotateShareLinkAsync(weddingId, actorUserId);
        return Ok(link);
    }

    /// <summary>
    /// Disables and clears the shareable invite link.
    /// </summary>
    [HttpDelete]
    public async Task<IActionResult> Disable([FromRoute] Guid weddingId)
    {
        if (!TryGetUserId(out var actorUserId))
        {
            return Unauthorized();
        }

        await _joinLinkService.DisableShareLinkAsync(weddingId, actorUserId);
        return NoContent();
    }

    private bool TryGetUserId(out Guid userId)
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out userId);
    }
}
