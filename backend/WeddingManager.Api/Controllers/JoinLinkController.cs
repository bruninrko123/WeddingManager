using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;

namespace WeddingManager.Api.Controllers;

/// <summary>
/// Public preview and authenticated request-to-join endpoints under <c>api/join-links</c>.
/// </summary>
[ApiController]
[Route("api/join-links")]
public class JoinLinkController : ControllerBase
{
    private readonly WeddingJoinLinkService _joinLinkService;

    public JoinLinkController(WeddingJoinLinkService joinLinkService)
    {
        _joinLinkService = joinLinkService;
    }

    /// <summary>
    /// Returns minimal public info for a shareable invite link without leaking private wedding details.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("preview")]
    public async Task<IActionResult> Preview([FromQuery] string? code)
    {
        var preview = await _joinLinkService.PreviewShareLinkAsync(code);
        return Ok(preview);
    }

    /// <summary>
    /// Submits a pending join request for the authenticated user (grants zero permissions until approved).
    /// </summary>
    [Authorize]
    [HttpPost("request")]
    public async Task<IActionResult> RequestToJoin([FromBody] SubmitJoinRequestDto? dto)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdValue, out var userId))
        {
            return Unauthorized();
        }

        var submission = await _joinLinkService.SubmitJoinRequestAsync(dto?.Code ?? string.Empty, userId);
        return Ok(submission);
    }
}
