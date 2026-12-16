using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;
using WeddingManager.Domain.Entities;


namespace WeddingManager.Api.Controllers
{
    /// <summary>
    /// Supplier management endpoints under <c>api/weddings/{weddingId}/suppliers</c>.
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/weddings/{weddingId:guid}/suppliers")]
    public class SupplierController: ControllerBase
    {
        private readonly SupplierService _supplierService;
        private readonly IAuthorizationService _authorizationService;

        public SupplierController(SupplierService supplierService, IAuthorizationService authorizationService)
        {
            _supplierService = supplierService;
            _authorizationService = authorizationService;
        }

        /// <summary>
        /// Lists archived suppliers for a wedding (requires <see cref="WeddingPolicies.ViewSuppliers"/>).
        /// </summary>
        [HttpGet("GetArchivedSuppliers")]
        [Authorize(Policy = WeddingPolicies.ViewSuppliers)]
        public async Task<IActionResult> GetArchivedSuppliers([FromRoute] Guid weddingId)
        {
            try
            {
                var suppliers = await _supplierService.GetArchivedSuppliersAsync(weddingId);
                var includeDocs = await CanViewSupplierDocumentsAsync();
                return Ok(suppliers.Select(s => MapToDto(s, includeDocs)));
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while retrieving archived suppliers: {ex.Message}");
            }
        }

        /// <summary>
        /// Updates an active supplier's details or status (requires <see cref="WeddingPolicies.ManageSuppliers"/>).
        /// </summary>
        [HttpPut("{supplierId:guid}")]
        [Authorize(Policy = WeddingPolicies.ManageSuppliers)]
        public async Task<IActionResult> UpdateSupplier([FromRoute] Guid weddingId, [FromRoute] Guid supplierId, [FromBody] UpdateSupplierDto updateSupplierDto)
        {

            
            try
            {
                var supplier = await _supplierService.UpdateSupplierAsync(supplierId, updateSupplierDto, weddingId);
                var includeDocs = await CanViewSupplierDocumentsAsync();
                return Ok(MapToDto(supplier, includeDocs));
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while updating the supplier: {ex.Message}");
            }
        }

        /// <summary>
        /// Soft-archives a supplier (requires <see cref="WeddingPolicies.ManageSuppliers"/>).
        /// </summary>
        [HttpDelete("{supplierId:guid}")]
        [Authorize(Policy = WeddingPolicies.ManageSuppliers)]
        public async Task<IActionResult> SoftDeleteSupplier([FromRoute] Guid weddingId, [FromRoute] Guid supplierId)
        {
            try
            {
                await _supplierService.SoftDeleteSupplierAsync(supplierId, weddingId);
                return NoContent();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while archiving the supplier: {ex.Message}");
            }
        }

        /// <summary>
        /// Lists active suppliers for a wedding (requires <see cref="WeddingPolicies.ViewSuppliers"/>).
        /// </summary>
        [HttpGet("GetAllSuppliers")]
        [Authorize(Policy = WeddingPolicies.ViewSuppliers)]
        public async Task<IActionResult> GetAllSuppliers([FromRoute] Guid weddingId)
        {
            try
            {
                var suppliers = await _supplierService.GetAllSuppliersAsync(weddingId);
                var includeDocs = await CanViewSupplierDocumentsAsync();
                return Ok(suppliers.Select(s => MapToDto(s, includeDocs)));
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while retrieving suppliers: {ex.Message}");
            }
        }

        /// <summary>
        /// Retrieves a supplier by ID, including archived suppliers for read-only viewing (requires <see cref="WeddingPolicies.ViewSuppliers"/>).
        /// </summary>
        [HttpGet("{supplierId:guid}")]
        [Authorize(Policy = WeddingPolicies.ViewSuppliers)]
        public async Task<IActionResult> GetSupplierById([FromRoute] Guid weddingId, [FromRoute] Guid supplierId)
        {
            try
            {
                var supplier = await _supplierService.GetSupplierByIdAsync(supplierId, weddingId, includeArchived: true);
                var includeDocs = await CanViewSupplierDocumentsAsync();
                return Ok(MapToDto(supplier, includeDocs));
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
                return this.StatusCode(500, $"An error occurred while retrieving the supplier: {ex.Message}");
            }
        }

        /// <summary>
        /// Creates a new supplier for a wedding (requires <see cref="WeddingPolicies.ManageSuppliers"/>).
        /// </summary>
        [HttpPost("CreateSupplier")]
        [Authorize(Policy = WeddingPolicies.ManageSuppliers)]
        public async Task<IActionResult> CreateSupplier([FromBody] CreateSupplierDto createSupplierDto, [FromRoute] Guid weddingId)
        {
            try
            {
                

                var createdSupplier = await _supplierService.CreateSupplierAsync(createSupplierDto, weddingId);
                var includeDocs = await CanViewSupplierDocumentsAsync();
                return CreatedAtAction(nameof(GetSupplierById), new { weddingId = weddingId, supplierId = createdSupplier.Id }, MapToDto(createdSupplier, includeDocs));
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while creating the supplier: {ex.Message}");
            }
        }

        // Roles with ViewSuppliers (such as Member) may not hold ViewSupplierDocuments;
        // check explicitly so document metadata is omitted from supplier responses when unauthorized.
        private async Task<bool> CanViewSupplierDocumentsAsync()
        {
            var result = await _authorizationService.AuthorizeAsync(User, WeddingPolicies.ViewSupplierDocuments);
            return result.Succeeded;
        }

        private static SupplierResponseDto MapToDto(Supplier supplier, bool includeDocuments)
        {
            return new SupplierResponseDto
            {
                Id = supplier.Id,
                WeddingId = supplier.WeddingId,
                Name = supplier.Name,
                Email = supplier.Email,
                PhoneNumber = supplier.PhoneNumber,
                Description = supplier.Description,
                Status = supplier.Status,
                Category = supplier.Category,
                CreatedAt = supplier.CreatedAt,
                IsArchived = supplier.IsArchived,
                ArchivedAt = supplier.ArchivedAt,
                // Hide all documents if caller lacks ViewSupplierDocuments, and exclude archived docs.
                Documents = includeDocuments
                    ? (supplier.SupplierDocuments ?? Enumerable.Empty<SupplierDocument>())
                        .Where(d => !d.IsArchived)
                        .Select(d => new SupplierDocumentDto
                        {
                            Id = d.Id,
                            FileName = d.FileName,
                            DocumentType = d.DocumentType,
                            UploadedAt = d.UploadedAt
                        })
                        .ToList()
                    : new List<SupplierDocumentDto>()
            };
        }

    }
}