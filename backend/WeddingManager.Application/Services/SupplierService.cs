using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.DTOs;

namespace WeddingManager.Application.Services
{
    public class SupplierService
    {
        private readonly ISupplierRepository _supplierRepository;

        public SupplierService(ISupplierRepository supplierRepository)
        {
            _supplierRepository = supplierRepository;
        }

        public async Task<Supplier> CreateSupplierAsync(CreateSupplierDto createSupplierDto, Guid weddingId)
        {
            if (createSupplierDto == null)
            {
                throw new ArgumentNullException(nameof(createSupplierDto));
            }

            if (string.IsNullOrWhiteSpace(createSupplierDto.Name))
            {
                throw new ArgumentException("Supplier name cannot be empty.", nameof(createSupplierDto.Name));
            }


            if (weddingId == Guid.Empty)
            {
                throw new ArgumentException("Invalid wedding ID.", nameof(weddingId));
            }

            var supplier = new Supplier
            {
                Id = Guid.NewGuid(),
                WeddingId = weddingId,

                Name = createSupplierDto.Name,
                Email = createSupplierDto.Email,
                PhoneNumber = createSupplierDto.PhoneNumber,
                Description = createSupplierDto.Description,
                Status = Enum.IsDefined(createSupplierDto.Status) ? createSupplierDto.Status : SupplierStatus.Researching
            };
            
                return await _supplierRepository.AddAsync(supplier);
            
        }

        public async Task<Supplier> GetSupplierByIdAsync(Guid id, Guid weddingId)
        {
            if (id == Guid.Empty)
            {
                throw new ArgumentException("Invalid supplier ID.", nameof(id));
            }

            if (weddingId == Guid.Empty)
            {
                throw new ArgumentException("Invalid wedding ID.", nameof(weddingId));
            }
            
            var supplier = await _supplierRepository.GetByIdAsync(id, weddingId);
            if (supplier == null)
            {
                throw new KeyNotFoundException($"Supplier with ID {id} not found.");
            }

            return supplier;
        }

        public async Task<IEnumerable<Supplier>> GetAllSuppliersAsync(Guid weddingId)
        {
            if(weddingId == Guid.Empty)
            {
                throw new ArgumentException("Invalid wedding ID.", nameof(weddingId));
            }

            return await _supplierRepository.GetAllAsync(weddingId);
        }

        public async Task<IEnumerable<Supplier>> GetArchivedSuppliersAsync(Guid weddingId)
        {
            if (weddingId == Guid.Empty)
            {
                throw new ArgumentException("Invalid wedding ID.", nameof(weddingId));
            }
            
            return await _supplierRepository.GetArchivedAsync(weddingId);
        }

        public async Task<Supplier> UpdateSupplierAsync(Guid id, UpdateSupplierDto updateSupplierDto, Guid weddingId)
        {
            if (id == Guid.Empty)
            {
                throw new ArgumentException("Invalid supplier ID.", nameof(id));
            }

            if(weddingId == Guid.Empty)
            {
                throw new ArgumentException("Invalid wedding ID.", nameof(weddingId));
            }

            if (updateSupplierDto == null)
            {
                throw new ArgumentNullException(nameof(updateSupplierDto));
            }

            if (string.IsNullOrWhiteSpace(updateSupplierDto.Name))
            {
                throw new ArgumentException("Supplier name cannot be empty.", nameof(updateSupplierDto.Name));
            }

            var supplier = await _supplierRepository.GetByIdAsync(id, weddingId);

            if (supplier == null)
            {
                throw new KeyNotFoundException($"Supplier with ID {id} not found.");
            }

            if (supplier.IsArchived)
            {
                throw new InvalidOperationException("Cannot update an archived supplier.");
            }
            
            supplier.Name = updateSupplierDto.Name;
            supplier.Email = updateSupplierDto.Email;
            supplier.PhoneNumber = updateSupplierDto.PhoneNumber;
            supplier.Description = updateSupplierDto.Description;
            if (Enum.IsDefined(updateSupplierDto.Status))
            {
                supplier.Status = updateSupplierDto.Status;
            }

            return await _supplierRepository.UpdateAsync(supplier);
            

        }

        public async Task SoftDeleteSupplierAsync(Guid id, Guid weddingId)
        {
            if (id == Guid.Empty)
            {
                throw new ArgumentException("Invalid supplier ID.", nameof(id));
            }

            if (weddingId == Guid.Empty)
            {
                throw new ArgumentException("Invalid wedding ID.", nameof(weddingId));
            }

            

            var supplier = await _supplierRepository.GetByIdAsync(id, weddingId);
            if (supplier == null)
            {
                throw new KeyNotFoundException($"Supplier with ID {id} not found.");
            }

            supplier.Archive();

            await _supplierRepository.SoftDeleteAsync(supplier);
        }

       

        
    }
}