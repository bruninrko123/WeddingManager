using System.Net;
using System.Security.Claims;
using Amazon.S3;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.Services;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Api.Controllers;

/// <summary>
/// S3-backed wedding gallery image endpoints under <c>api/weddings/{weddingId}/images</c>.
/// </summary>
[Authorize]
[ApiController]
[Route("api/weddings/{weddingId:guid}/images")]
public class WeddingImageController : ControllerBase
{
    private readonly WeddingImageService _weddingImageService;

    public WeddingImageController(WeddingImageService weddingImageService)
    {
        _weddingImageService = weddingImageService;
    }

    /// <summary>
    /// Lists gallery images for a wedding, optionally filtered by category (requires <see cref="WeddingPolicies.ViewWedding"/>).
    /// </summary>
    [HttpGet]
    [Authorize(Policy = WeddingPolicies.ViewWedding)]
    public async Task<IActionResult> GetImages(
        [FromRoute] Guid weddingId,
        [FromQuery] WeddingImageCategory? category = null)
    {
        var images = await _weddingImageService.GetImagesAsync(weddingId, category);
        return Ok(images);
    }

    /// <summary>
    /// Streams a wedding gallery photo from private S3 storage (requires <see cref="WeddingPolicies.ViewWedding"/>).
    /// </summary>
    [HttpGet("{imageId:guid}/content")]
    [Authorize(Policy = WeddingPolicies.ViewWedding)]
    public async Task<IActionResult> GetImageContent([FromRoute] Guid weddingId, [FromRoute] Guid imageId)
    {
        try
        {
            var storedFile = await _weddingImageService.GetImageContentAsync(weddingId, imageId);
            return File(storedFile.Content, storedFile.ContentType);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return NotFound();
        }
    }

    /// <summary>
    /// Uploads a wedding photo to S3 and saves gallery metadata (requires <see cref="WeddingPolicies.UploadImages"/>).
    /// </summary>
    [HttpPost("upload")]
    [Authorize(Policy = WeddingPolicies.UploadImages)]
    public async Task<IActionResult> Upload(
        [FromRoute] Guid weddingId,
        [FromForm] IFormFile file,
        [FromForm] WeddingImageCategory? category = null,
        [FromForm] string? caption = null)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        if (file == null || file.Length == 0)
        {
            return BadRequest("No file was provided.");
        }

        try
        {
            await using var stream = file.OpenReadStream();
            var created = await _weddingImageService.UploadImageAsync(
                weddingId,
                userId,
                stream,
                file.FileName,
                file.ContentType,
                file.Length,
                category,
                caption);

            return Ok(created);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
    }

    /// <summary>
    /// Updates caption/category or replaces an existing photo (allowed for <see cref="WeddingPolicies.ManageImages"/> or original uploader).
    /// </summary>
    [HttpPut("{imageId:guid}")]
    [Authorize(Policy = WeddingPolicies.ViewWedding)]
    public async Task<IActionResult> Update(
        [FromRoute] Guid weddingId,
        [FromRoute] Guid imageId,
        [FromForm] WeddingImageCategory? category = null,
        [FromForm] string? caption = null,
        [FromForm] IFormFile? file = null)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            if (file != null && file.Length > 0)
            {
                await using var stream = file.OpenReadStream();
                var updated = await _weddingImageService.UpdateImageAsync(
                    weddingId,
                    imageId,
                    userId,
                    category,
                    caption,
                    stream,
                    file.FileName,
                    file.ContentType,
                    file.Length);
                return Ok(updated);
            }

            var updatedMeta = await _weddingImageService.UpdateImageAsync(
                weddingId,
                imageId,
                userId,
                category,
                caption);
            return Ok(updatedMeta);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
    }

    /// <summary>
    /// Deletes a gallery photo from PostgreSQL and S3 (allowed for <see cref="WeddingPolicies.ManageImages"/> or original uploader).
    /// </summary>
    [HttpDelete("{imageId:guid}")]
    [Authorize(Policy = WeddingPolicies.ViewWedding)]
    public async Task<IActionResult> Delete([FromRoute] Guid weddingId, [FromRoute] Guid imageId)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            await _weddingImageService.DeleteImageAsync(weddingId, imageId, userId);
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
    }

    private bool TryGetUserId(out Guid userId)
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out userId);
    }
}
