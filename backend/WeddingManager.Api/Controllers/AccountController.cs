using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Services;

namespace WeddingManager.Api.Controllers;

/// <summary>
/// Authenticated endpoints for managing the current user's profile, credentials, and avatar.
/// </summary>
[Authorize]
[ApiController]
public class AccountController : ControllerBase
{
    private readonly AccountService _accountService;

    public AccountController(AccountService accountService)
    {
        _accountService = accountService;
    }

    /// <summary>
    /// Updates the signed-in user's name and bio.
    /// </summary>
    [HttpPut("api/account/profile")]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto dto)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var user = await _accountService.UpdateProfileAsync(userId, dto);
        return Ok(user);
    }

    /// <summary>
    /// Updates the signed-in user's preferred UI and email language.
    /// </summary>
    [HttpPut("api/account/language")]
    public async Task<IActionResult> UpdateLanguage([FromBody] UpdateLanguageDto dto)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var user = await _accountService.UpdateLanguageAsync(userId, dto);
        return Ok(user);
    }

    /// <summary>
    /// Updates the signed-in user's email after verifying their current password, returning a refreshed JWT session.
    /// </summary>
    [HttpPut("api/account/email")]
    public async Task<IActionResult> UpdateEmail([FromBody] UpdateEmailDto dto)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var session = await _accountService.UpdateEmailAsync(userId, dto);
        return Ok(session);
    }

    /// <summary>
    /// Changes the signed-in user's password after verifying their current password.
    /// </summary>
    [HttpPut("api/account/password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        await _accountService.ChangePasswordAsync(userId, dto);
        return NoContent();
    }

    /// <summary>
    /// Uploads and sets the signed-in user's profile avatar image.
    /// </summary>
    [HttpPost("api/account/avatar")]
    public async Task<IActionResult> UploadAvatar(IFormFile file)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        if (file == null || file.Length == 0)
        {
            throw new ValidationException("No image file was provided.");
        }

        await using var stream = file.OpenReadStream();
        var user = await _accountService.UploadAvatarAsync(userId, stream, file.ContentType, file.Length);
        return Ok(user);
    }

    /// <summary>
    /// Deletes the signed-in user's profile avatar image.
    /// </summary>
    [HttpDelete("api/account/avatar")]
    public async Task<IActionResult> DeleteAvatar()
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var user = await _accountService.DeleteAvatarAsync(userId);
        return Ok(user);
    }

    /// <summary>
    /// Streams a user's avatar image from private object storage.
    /// </summary>
    [HttpGet("api/users/{userId:guid}/avatar")]
    public async Task<IActionResult> GetUserAvatar([FromRoute] Guid userId)
    {
        var storedFile = await _accountService.GetUserAvatarAsync(userId);
        return File(storedFile.Content, storedFile.ContentType);
    }

    private bool TryGetUserId(out Guid userId)
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out userId);
    }
}
