using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.Interfaces;

namespace WeddingManager.Api.Controllers
{
    /// <summary>
    /// S3-backed wedding gallery image endpoints under <c>api/weddings/{weddingId}/images</c>.
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/weddings/{weddingId}/images")]
    public class WeddingImageController: ControllerBase
    {
        private readonly IFileStorage _fileStorage;

        public WeddingImageController(IFileStorage fileStorage)
        {
            _fileStorage = fileStorage;
        }

        /// <summary>
        /// Verifies the storage key is prefixed with this wedding's image folder to prevent cross-wedding access.
        /// </summary>
        public async Task<bool> KeyBelongsToWedding(string key, Guid weddingId)
        {
            var weddingImagePrefix = $"weddings/{weddingId}/images/";
            if (!key.StartsWith(weddingImagePrefix, StringComparison.Ordinal) ||
                key.Length == weddingImagePrefix.Length)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// Uploads a wedding image to S3 (requires <see cref="WeddingPolicies.UploadImages"/>).
        /// </summary>
        [HttpPost("upload")]
        [Authorize(Policy = WeddingPolicies.UploadImages)]
        public async Task<IActionResult> Upload(Guid weddingId, IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest("No file was provided.");
            }

            await using var stream = file.OpenReadStream();

            var uniqueFileName = $"{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";
            var key = $"weddings/{weddingId}/images/{uniqueFileName}";
            var contentType = file.ContentType;

            var result = await _fileStorage.UploadAsync(stream, key, contentType);

            return Ok(new { FileName = result });
        }

        /// <summary>
        /// Replaces an existing wedding image in S3 (requires <see cref="WeddingPolicies.ManageImages"/>).
        /// </summary>
        [HttpPut("update")]
        [Authorize(Policy = WeddingPolicies.ManageImages)]
        public async Task<IActionResult> Update(Guid weddingId, [FromQuery] string key, IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest("No file was provided.");
            }

            if (string.IsNullOrEmpty(key))
            {
                return BadRequest("Key cannot be null or empty.");
            }

            if (!await KeyBelongsToWedding(key, weddingId))
            {
                return BadRequest("The image does not belong to this wedding.");
            }

            await using var stream = file.OpenReadStream();
            var contentType = file.ContentType;

            var result = await _fileStorage.UpdateAsync(stream, key, contentType);

            return Ok(new { FileName = result });
        }

        /// <summary>
        /// Deletes a wedding image from S3 (requires <see cref="WeddingPolicies.ManageImages"/>).
        /// </summary>
        [HttpDelete("delete")]
        [Authorize(Policy = WeddingPolicies.ManageImages)]
        public async Task<IActionResult> Delete(Guid weddingId, [FromQuery] string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return BadRequest("Key cannot be null or empty.");
            }

            //validate that this image belongs to this weddingId, if not return BadRequest
            if (!await KeyBelongsToWedding(key, weddingId))
            {
                return BadRequest("The image does not belong to this wedding.");
            }

            await _fileStorage.DeleteAsync(key);
            return Ok();
        }
    }
}

