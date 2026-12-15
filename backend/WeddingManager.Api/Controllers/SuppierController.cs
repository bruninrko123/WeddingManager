using Microsoft.AspNetCore.Mvc;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;


namespace WeddingManager.Api.Controllers
{
    [ApiController]
    [Route("api/weddings/{weddingId:guid}/suppliers")]
    public class SupplierController: ControllerBase
    {
        private readonly SupplierService _supplierService;

        public SupplierController(SupplierService supplierService)
        {
            _supplierService = supplierService;
        }

        [HttpGet("GetArchivedSuppliers")]
        public async Task<IActionResult> GetArchivedSuppliers([FromRoute] Guid weddingId)
        {
            try
            {
                var suppliers = await _supplierService.GetArchivedSuppliersAsync(weddingId);
                return Ok(suppliers);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while retrieving archived suppliers: {ex.Message}");
            }
        }

        [HttpPut("{supplierId:guid}")]
        public async Task<IActionResult> UpdateSupplier([FromRoute] Guid weddingId, [FromRoute] Guid supplierId, [FromBody] UpdateSupplierDto updateSupplierDto)
        {

            
            try
            {
                var supplier = await _supplierService.UpdateSupplierAsync(supplierId, updateSupplierDto, weddingId);
                return Ok(supplier);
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
                return this.StatusCode(500, $"An error occurred while updating the supplier: {ex.Message}");
            }
        }

        [HttpDelete("{supplierId:guid}")]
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
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while archiving the supplier: {ex.Message}");
            }
        }

        [HttpGet("GetAllSuppliers")]
        public async Task<IActionResult> GetAllSuppliers([FromRoute] Guid weddingId)
        {
            try
            {
                var suppliers = await _supplierService.GetAllSuppliersAsync(weddingId);
                return Ok(suppliers);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while retrieving suppliers: {ex.Message}");
            }
        }

        [HttpGet("{supplierId:guid}")]
        public async Task<IActionResult> GetSupplierById([FromRoute] Guid weddingId, [FromRoute] Guid supplierId)
        {
            try
            {
                var supplier = await _supplierService.GetSupplierByIdAsync(supplierId, weddingId);
                return Ok(supplier);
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

        [HttpPost("CreateSupplier")]
        public async Task<IActionResult> CreateSupplier([FromBody] CreateSupplierDto createSupplierDto, [FromRoute] Guid weddingId)
        {
            try
            {
                

                var createdSupplier = await _supplierService.CreateSupplierAsync(createSupplierDto, weddingId);
                return CreatedAtAction(nameof(GetSupplierById), new { weddingId = weddingId, supplierId = createdSupplier.Id }, createdSupplier);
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

    }
}