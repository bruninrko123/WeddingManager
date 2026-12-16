using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;

namespace WeddingManager.Api.Controllers;

/// <summary>
/// Manages wedding member invitations, role changes, and removals under <c>api/weddings/{weddingId}/members</c>.
/// </summary>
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

    /// <summary>
    /// Lists all members of a wedding (requires <see cref="WeddingPolicies.ViewWedding"/>).
    /// </summary>
    [HttpGet]
    [Authorize(Policy = WeddingPolicies.ViewWedding)]
    public async Task<IActionResult> GetMembers([FromRoute] Guid weddingId)
    {
        var members = await _weddingMemberService.GetMembersAsync(weddingId);
        return Ok(members);
    }

    /// <summary>
    /// Invites an existing registered user to the wedding with a role (requires <see cref="WeddingPolicies.ManageMembers"/>).
    /// </summary>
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

    /// <summary>
    /// Updates a member's role within hierarchy and last-owner constraints (requires <see cref="WeddingPolicies.ManageMembers"/>).
    /// </summary>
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

    /// <summary>
    /// Removes a member from a wedding, blocking removal of the last owner (requires <see cref="WeddingPolicies.ManageMembers"/>).
    /// </summary>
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
