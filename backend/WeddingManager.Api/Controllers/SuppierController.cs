using Microsoft.AspNetCore.Mvc;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;


namespace WeddingManager.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class SupplierController: ControllerBase
    {
        private readonly SupplierService _supplierService;

        public SupplierController(SupplierService supplierService)
        {
            _supplierService = supplierService;
        }

        [HttpGet("GetArchivedSuppliers")]
        public async Task<IActionResult> GetArchivedSuppliers()
        {
            try
            {
                var suppliers = await _supplierService.GetArchivedSuppliersAsync();
                return Ok(suppliers);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while retrieving archived suppliers: {ex.Message}");
            }
        }

        [HttpDelete("SoftDeleteSupplier")]
        public async Task<IActionResult> SoftDeleteSupplier(Guid id)
        {
            try
            {
                await _supplierService.SoftDeleteSupplierAsync(id);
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
        public async Task<IActionResult> GetAllSuppliers()
        {
            try
            {
                var suppliers = await _supplierService.GetAllSuppliersAsync();
                return Ok(suppliers);
            }
            catch (Exception ex)
            {
                return this.StatusCode(500, $"An error occurred while retrieving suppliers: {ex.Message}");
            }
        }

        [HttpGet("GetSupplierById/{id}")]
        public async Task<IActionResult> GetSupplierById(Guid id)
        {
            try
            {
                var supplier = await _supplierService.GetSupplierByIdAsync(id);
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
        public async Task<IActionResult> CreateSupplier(CreateSupplierDto createSupplierDto)
        {
            try
            {
                var supplier = new CreateSupplierDto
                {
                    Name = createSupplierDto.Name,
                    Email = createSupplierDto.Email,
                    PhoneNumber = createSupplierDto.PhoneNumber,
                    Description = createSupplierDto.Description
                };

                var createdSupplier = await _supplierService.CreateSupplierAsync(supplier);
                return CreatedAtAction(nameof(GetSupplierById), new { id = createdSupplier.Id }, createdSupplier);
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