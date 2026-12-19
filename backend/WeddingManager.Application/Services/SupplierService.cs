using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.DTOs;

namespace WeddingManager.Application.Services
{
    /// <summary>
    /// Manages wedding suppliers, pipeline statuses, and soft-archiving.
    /// </summary>
    public class SupplierService
    {
        private readonly ISupplierRepository _supplierRepository;
        private readonly IRequestDiagnostics _diagnostics;

        public SupplierService(ISupplierRepository supplierRepository, IRequestDiagnostics diagnostics)
        {
            _supplierRepository = supplierRepository;
            _diagnostics = diagnostics;
        }

        /// <summary>
        /// Creates a supplier for a wedding, defaulting invalid statuses to <see cref="SupplierStatus.Researching"/>.
        /// </summary>
        public async Task<Supplier> CreateSupplierAsync(CreateSupplierDto createSupplierDto, Guid weddingId)
        {
            if (createSupplierDto == null)
            {
                throw new ValidationException("Supplier details are required.");
            }

            if (string.IsNullOrWhiteSpace(createSupplierDto.Name))
            {
                throw new ValidationException("Supplier name cannot be empty.");
            }


            if (weddingId == Guid.Empty)
            {
                throw new ValidationException("Invalid wedding ID.");
            }

            var supplier = new Supplier
            {
                Id = Guid.NewGuid(),
                WeddingId = weddingId,

                Name = createSupplierDto.Name,
                Email = createSupplierDto.Email,
                PhoneNumber = createSupplierDto.PhoneNumber,
                Description = createSupplierDto.Description,
                Status = Enum.IsDefined(createSupplierDto.Status) ? createSupplierDto.Status : SupplierStatus.Researching,
                Category = Enum.IsDefined(createSupplierDto.Category) ? createSupplierDto.Category : SupplierCategory.Other
            };
            
            return await ExecuteDatabaseOperationAsync(
                supplier.Id,
                weddingId,
                "CreateSupplier",
                "Persisting new supplier.",
                () => _supplierRepository.AddAsync(supplier));
            
        }

        /// <summary>
        /// Retrieves a supplier scoped to <paramref name="weddingId"/>.
        /// </summary>
        public async Task<Supplier> GetSupplierByIdAsync(Guid id, Guid weddingId, bool includeArchived = false)
        {
            if (id == Guid.Empty)
            {
                throw new ValidationException("Invalid supplier ID.");
            }

            if (weddingId == Guid.Empty)
            {
                throw new ValidationException("Invalid wedding ID.");
            }
            
            var supplier = await _supplierRepository.GetByIdAsync(id, weddingId, includeArchived);
            if (supplier == null)
            {
                throw new NotFoundException($"Supplier with ID {id} not found.");
            }

            return supplier;
        }

        /// <summary>
        /// Lists active (non-archived) suppliers for a wedding.
        /// </summary>
        public async Task<IEnumerable<Supplier>> GetAllSuppliersAsync(Guid weddingId)
        {
            if(weddingId == Guid.Empty)
            {
                throw new ValidationException("Invalid wedding ID.");
            }

            return await _supplierRepository.GetAllAsync(weddingId);
        }

        /// <summary>
        /// Lists archived suppliers for a wedding.
        /// </summary>
        public async Task<IEnumerable<Supplier>> GetArchivedSuppliersAsync(Guid weddingId)
        {
            if (weddingId == Guid.Empty)
            {
                throw new ValidationException("Invalid wedding ID.");
            }
            
            return await _supplierRepository.GetArchivedAsync(weddingId);
        }

        /// <summary>
        /// Updates an active supplier; archived suppliers are treated as read-only.
        /// </summary>
        public async Task<Supplier> UpdateSupplierAsync(Guid id, UpdateSupplierDto updateSupplierDto, Guid weddingId)
        {
            if (id == Guid.Empty)
            {
                throw new ValidationException("Invalid supplier ID.");
            }

            if(weddingId == Guid.Empty)
            {
                throw new ValidationException("Invalid wedding ID.");
            }

            if (updateSupplierDto == null)
            {
                throw new ValidationException("Supplier details are required.");
            }

            if (string.IsNullOrWhiteSpace(updateSupplierDto.Name))
            {
                throw new ValidationException("Supplier name cannot be empty.");
            }

            var supplier = await _supplierRepository.GetByIdAsync(id, weddingId);

            if (supplier == null)
            {
                throw new NotFoundException($"Supplier with ID {id} not found.");
            }

            if (supplier.IsArchived)
            {
                throw new ConflictException("Cannot update an archived supplier.");
            }
            
            supplier.Name = updateSupplierDto.Name;
            supplier.Email = updateSupplierDto.Email;
            supplier.PhoneNumber = updateSupplierDto.PhoneNumber;
            supplier.Description = updateSupplierDto.Description;
            if (Enum.IsDefined(updateSupplierDto.Status))
            {
                supplier.Status = updateSupplierDto.Status;
            }
            if (Enum.IsDefined(updateSupplierDto.Category))
            {
                supplier.Category = updateSupplierDto.Category;
            }

            return await ExecuteDatabaseOperationAsync(
                supplier.Id,
                weddingId,
                "UpdateSupplier",
                "Updating supplier details.",
                () => _supplierRepository.UpdateAsync(supplier),
                changedFields: new[]
                {
                    nameof(Supplier.Name),
                    nameof(Supplier.Email),
                    nameof(Supplier.PhoneNumber),
                    nameof(Supplier.Description),
                    nameof(Supplier.Status),
                    nameof(Supplier.Category)
                });
            

        }

        /// <summary>
        /// Soft-deletes a supplier via <see cref="Supplier.Archive"/> without removing historical data.
        /// </summary>
        public async Task SoftDeleteSupplierAsync(Guid id, Guid weddingId)
        {
            if (id == Guid.Empty)
            {
                throw new ValidationException("Invalid supplier ID.");
            }

            if (weddingId == Guid.Empty)
            {
                throw new ValidationException("Invalid wedding ID.");
            }

            

            var supplier = await _supplierRepository.GetByIdAsync(id, weddingId);
            if (supplier == null)
            {
                throw new NotFoundException($"Supplier with ID {id} not found.");
            }

            supplier.Archive();

            await ExecuteDatabaseOperationAsync(
                supplier.Id,
                weddingId,
                "ArchiveSupplier",
                "Archiving supplier.",
                async () =>
                {
                    await _supplierRepository.SoftDeleteAsync(supplier);
                    return true;
                },
                changedFields: new[] { nameof(Supplier.IsArchived), nameof(Supplier.ArchivedAt) });
        }

        private async Task<T> ExecuteDatabaseOperationAsync<T>(
            Guid supplierId,
            Guid weddingId,
            string operation,
            string description,
            Func<Task<T>> action,
            string[]? changedFields = null)
        {
            _diagnostics.Record(
                "DatabaseSaveStarted",
                description,
                new
                {
                    entity = "Supplier",
                    entityId = supplierId,
                    weddingId,
                    operation,
                    changedFields,
                    transactionStatus = "Pending"
                });

            try
            {
                var result = await action();
                _diagnostics.Record(
                    "DatabaseSaveCompleted",
                    $"{operation} committed.",
                    new
                    {
                        entity = "Supplier",
                        entityId = supplierId,
                        weddingId,
                        operation,
                        changedFields,
                        transactionStatus = "Committed"
                    });
                return result;
            }
            catch (Exception ex)
            {
                _diagnostics.Record(
                    "DatabaseSaveFailed",
                    $"{operation} failed.",
                    new
                    {
                        entity = "Supplier",
                        entityId = supplierId,
                        weddingId,
                        operation,
                        changedFields,
                        transactionStatus = "RolledBack",
                        exceptionType = ex.GetType().Name
                    });
                throw;
            }
        }

       

        
    }
}