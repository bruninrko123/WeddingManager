using Microsoft.AspNetCore.Mvc;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;


namespace WeddingManager.Api.Controllers
{
    [ApiController]
    [Route("api/weddings/{weddingId:guid}/suppliers/{supplierId:guid}/documents")]
    public class SupplierDocumentController : ControllerBase
    {
        private readonly SupplierDocumentService _supplierDocumentService;


        public SupplierDocumentController(SupplierDocumentService supplierDocumentService)
        {
            _supplierDocumentService = supplierDocumentService;
        }

        [HttpGet("GetSupplierDocuments")]
        public async Task<IActionResult> GetSupplierDocuments([FromRoute] Guid supplierId, [FromRoute] Guid weddingId)
        {
            try
            {
                var documents = await _supplierDocumentService.GetAllSupplierDocumentsAsync(supplierId, weddingId);
                return Ok(documents);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while retrieving supplier documents: {ex.Message}");
            }
        }

        [HttpGet("{documentId:guid}/download")]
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
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while downloading the supplier document: {ex.Message}");
            }
        }


        [HttpPost("UploadSupplierDocument")]
        public async Task<IActionResult> UploadSupplierDocument([FromRoute] Guid supplierId, [FromRoute] Guid weddingId, IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest("No file was provided.");
            }

            try
            {
                await using var stream = file.OpenReadStream();
                var uploadedDocument = await _supplierDocumentService.UploadSupplierDocumentAsync(supplierId, weddingId, stream, file.FileName, file.ContentType);

                return Ok(new { DocumentId = uploadedDocument.Id });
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


    }

}