using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;
using WeddingManager.Domain.Enums;


namespace WeddingManager.Api.Controllers
{
    /// <summary>
    /// Endpoints for listing, uploading, downloading, and archiving supplier documents.
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/weddings/{weddingId:guid}/suppliers/{supplierId:guid}/documents")]
    public class SupplierDocumentController : ControllerBase
    {
        private readonly SupplierDocumentService _supplierDocumentService;


        public SupplierDocumentController(SupplierDocumentService supplierDocumentService)
        {
            _supplierDocumentService = supplierDocumentService;
        }

        /// <summary>
        /// Lists active documents for a supplier (requires <see cref="WeddingPolicies.ViewSupplierDocuments"/>).
        /// </summary>
        [HttpGet("GetSupplierDocuments")]
        [Authorize(Policy = WeddingPolicies.ViewSupplierDocuments)]
        public async Task<IActionResult> GetSupplierDocuments([FromRoute] Guid supplierId, [FromRoute] Guid weddingId)
        {
            try
            {
                var documents = await _supplierDocumentService.GetAllSupplierDocumentsAsync(supplierId, weddingId);
                return Ok(documents);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while retrieving supplier documents: {ex.Message}");
            }
        }

        /// <summary>
        /// Streams a non-archived document file from storage (requires <see cref="WeddingPolicies.ViewSupplierDocuments"/>).
        /// </summary>
        [HttpGet("{documentId:guid}/download")]
        [Authorize(Policy = WeddingPolicies.ViewSupplierDocuments)]
        public async Task<IActionResult> DownloadSupplierDocument([FromRoute] Guid documentId, [FromRoute] Guid supplierId, [FromRoute] Guid weddingId)
        {
            try
            {
                var storedFile = await _supplierDocumentService.DownloadSupplierDocumentAsync(documentId, supplierId, weddingId);

                if (storedFile == null)
                {
                    return NotFound();
                }

                return File(storedFile.Content, storedFile.ContentType);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while downloading the supplier document: {ex.Message}");
            }
        }


        /// <summary>
        /// Uploads a document file and links it to a supplier (requires <see cref="WeddingPolicies.ManageSupplierDocuments"/>).
        /// </summary>
        [HttpPost("UploadSupplierDocument")]
        [Authorize(Policy = WeddingPolicies.ManageSupplierDocuments)]
        public async Task<IActionResult> UploadSupplierDocument([FromRoute] Guid supplierId, [FromRoute] Guid weddingId, IFormFile file, [FromForm] DocumentType? documentType = null)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest("No file was provided.");
            }

            try
            {
                await using var stream = file.OpenReadStream();
                var uploadedDocument = await _supplierDocumentService.UploadSupplierDocumentAsync(supplierId, weddingId, stream, file.FileName, file.ContentType, documentType);

                return Ok(new { DocumentId = uploadedDocument.Id });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while uploading the supplier document: {ex.Message}");
            }
        }

        /// <summary>
        /// Soft-archives a supplier document (requires <see cref="WeddingPolicies.ManageSupplierDocuments"/>).
        /// </summary>
        [HttpDelete("{documentId:guid}")]
        [Authorize(Policy = WeddingPolicies.ManageSupplierDocuments)]
        public async Task<IActionResult> ArchiveSupplierDocument([FromRoute] Guid weddingId, [FromRoute] Guid supplierId, [FromRoute] Guid documentId)
        {
            try
            {
                await _supplierDocumentService.ArchiveSupplierDocumentAsync(documentId, supplierId, weddingId);
                return NoContent();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while archiving the supplier document: {ex.Message}");
            }
        }


    }

}