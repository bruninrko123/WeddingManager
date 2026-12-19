using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.Exceptions;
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
            var documents = await _supplierDocumentService.GetAllSupplierDocumentsAsync(supplierId, weddingId);
            return Ok(documents);
        }

        /// <summary>
        /// Streams a non-archived document file from storage (requires <see cref="WeddingPolicies.ViewSupplierDocuments"/>).
        /// </summary>
        [HttpGet("{documentId:guid}/download")]
        [Authorize(Policy = WeddingPolicies.ViewSupplierDocuments)]
        public async Task<IActionResult> DownloadSupplierDocument([FromRoute] Guid documentId, [FromRoute] Guid supplierId, [FromRoute] Guid weddingId)
        {
            var storedFile = await _supplierDocumentService.DownloadSupplierDocumentAsync(documentId, supplierId, weddingId);

            if (storedFile == null)
            {
                return NotFound();
            }

            return File(storedFile.Content, storedFile.ContentType);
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
                throw new ValidationException("No file was provided.");
            }

            await using var stream = file.OpenReadStream();
            var uploadedDocument = await _supplierDocumentService.UploadSupplierDocumentAsync(supplierId, weddingId, stream, file.FileName, file.ContentType, documentType);

            return Ok(new { DocumentId = uploadedDocument.Id });
        }

        /// <summary>
        /// Soft-archives a supplier document (requires <see cref="WeddingPolicies.ManageSupplierDocuments"/>).
        /// </summary>
        [HttpDelete("{documentId:guid}")]
        [Authorize(Policy = WeddingPolicies.ManageSupplierDocuments)]
        public async Task<IActionResult> ArchiveSupplierDocument([FromRoute] Guid weddingId, [FromRoute] Guid supplierId, [FromRoute] Guid documentId)
        {
            await _supplierDocumentService.ArchiveSupplierDocumentAsync(documentId, supplierId, weddingId);
            return NoContent();
        }
    }
}
