using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;

namespace WeddingManager.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/weddings/{weddingId:guid}/members")]
public class WeddingMemberController : ControllerBase
{
    private readonly WeddingMemberService _weddingMemberService;

    public WeddingMemberController(WeddingMemberService weddingMemberService)
    {
        _weddingMemberService = weddingMemberService;
    }

    [HttpGet]
    [Authorize(Policy = WeddingPolicies.ViewWedding)]
    public async Task<IActionResult> GetMembers([FromRoute] Guid weddingId)
    {
        var members = await _weddingMemberService.GetMembersAsync(weddingId);
        return Ok(members);
    }

    [HttpPost]
    [Authorize(Policy = WeddingPolicies.ManageMembers)]
    public async Task<IActionResult> AddMember([FromRoute] Guid weddingId, [FromBody] AddWeddingMemberDto dto)
    {
        if (!TryGetUserId(out var actorUserId))
        {
            return Unauthorized();
        }

        try
        {
            var member = await _weddingMemberService.AddMemberAsync(weddingId, actorUserId, dto);
            return Ok(member);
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
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPut("{userId:guid}")]
    [Authorize(Policy = WeddingPolicies.ManageMembers)]
    public async Task<IActionResult> UpdateMemberRole(
        [FromRoute] Guid weddingId,
        [FromRoute] Guid userId,
        [FromBody] UpdateWeddingMemberRoleDto dto)
    {
        if (!TryGetUserId(out var actorUserId))
        {
            return Unauthorized();
        }

        try
        {
            var updated = await _weddingMemberService.UpdateMemberRoleAsync(weddingId, userId, actorUserId, dto);
            return Ok(updated);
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
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpDelete("{userId:guid}")]
    [Authorize(Policy = WeddingPolicies.ManageMembers)]
    public async Task<IActionResult> RemoveMember([FromRoute] Guid weddingId, [FromRoute] Guid userId)
    {
        if (!TryGetUserId(out var actorUserId))
        {
            return Unauthorized();
        }

        try
        {
            await _weddingMemberService.RemoveMemberAsync(weddingId, userId, actorUserId);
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
