    using WeddingManager.Domain.Entities;
    using WeddingManager.Domain.Enums;
    using WeddingManager.Application.Interfaces;
    using Microsoft.Extensions.Logging;
using WeddingManager.Application.DTOs;

namespace WeddingManager.Application.Services
{
    /// <summary>
    /// Coordinates supplier document uploads/downloads in object storage alongside DB metadata.
    /// </summary>
    public class SupplierDocumentService
    {
        private readonly ISupplierDocumentRepository _supplierDocumentRepository;
        private readonly IFileStorage _fileStorage;

        private readonly ISupplierRepository _supplierRepository;
        private readonly ILogger<SupplierDocumentService> _logger;

        public SupplierDocumentService(ISupplierDocumentRepository supplierDocumentRepository, IFileStorage fileStorage, ISupplierRepository supplierRepository, ILogger<SupplierDocumentService> logger)
        {
            _supplierDocumentRepository = supplierDocumentRepository;
            _fileStorage = fileStorage;
            _supplierRepository = supplierRepository;
            _logger = logger;
        }

        /// <summary>
        /// Uploads a document to object storage and records its metadata, cleaning up S3 if the DB save fails.
        /// </summary>
        public async Task<SupplierDocument> UploadSupplierDocumentAsync(
            Guid supplierId,
            Guid weddingId,
            Stream file,
            string fileName,
            string contentType,
            DocumentType? documentType = null
        )
        {
            if (supplierId == Guid.Empty)
            {
                throw new ArgumentException("Supplier ID cannot be empty.", nameof(supplierId));
            }

            if(weddingId == Guid.Empty)
            {
                throw new ArgumentException("Wedding ID cannot be empty.", nameof(weddingId));
            }

            if (file == null || file.Length == 0)
            {
                throw new ArgumentException("File cannot be null or empty.", nameof(file));
            }

            if (string.IsNullOrEmpty(fileName))
            {
                throw new ArgumentException("File name cannot be null or empty.", nameof(fileName));
            }

            if (string.IsNullOrEmpty(contentType))
            {
                throw new ArgumentException("Content type cannot be null or empty.", nameof(contentType));
            }

            var supplier = await _supplierRepository.GetByIdAsync(supplierId, weddingId);
            if (supplier == null)
            {
                throw new KeyNotFoundException($"Supplier with ID {supplierId} not found.");
            }

            // Prefix with a GUID to avoid S3 key collisions while preserving the original FileName in the DB.
            var uniqueFileName = $"{Guid.NewGuid()}{Path.GetExtension(fileName)}";
            var key = $"suppliers/{supplierId}/documents/{uniqueFileName}";

            var storageKey = await _fileStorage.UploadAsync(file, key, contentType);

            try
            {


                var supplierDocument = new SupplierDocument
                {

                    SupplierId = supplierId,
                    FileName = fileName,
                    StorageKey = storageKey,
                    DocumentType = documentType,
                    UploadedAt = DateTime.UtcNow
                };

                var savedDocument = await _supplierDocumentRepository.AddAsync(supplierDocument);

                return savedDocument;
            }
            catch (Exception ex)
            {
                try
                {
                    // If saving to the database fails, delete the uploaded file from storage
                    await _fileStorage.DeleteAsync(storageKey);

                }
                catch (Exception cleanupException)
                {
                    // Log and swallow cleanup errors so the original DB failure is surfaced to the caller.
                    _logger.LogError(cleanupException, "Failed to cleanup the uploaded file {StorageKey} from storage after a database save failure.", storageKey);
                }

                throw;
            }
        }


        /// <summary>
        /// Lists active documents for a supplier after verifying the supplier belongs to <paramref name="weddingId"/>.
        /// </summary>
        public async Task<IEnumerable<SupplierDocumentDto>> GetAllSupplierDocumentsAsync(Guid supplierId, Guid weddingId)
        {
            if (supplierId == Guid.Empty)
            {
                throw new ArgumentException("Supplier ID cannot be empty.", nameof(supplierId));
            }

            if(weddingId == Guid.Empty)
            {
                throw new ArgumentException("Wedding ID cannot be empty.", nameof(weddingId));
            }

            var supplierExists = await _supplierRepository.ExistsAsync(supplierId, weddingId, includeArchived: true);
            if (!supplierExists)
            {
                throw new KeyNotFoundException($"Supplier with ID {supplierId} not found.");
            }

            return await _supplierDocumentRepository.GetAllBySupplierIdAsync(supplierId);
        }

        /// <summary>
        /// Downloads a non-archived document from storage after verifying supplier and wedding ownership.
        /// </summary>
        public async Task<StoredFile> DownloadSupplierDocumentAsync(Guid documentId, Guid supplierId, Guid weddingId)
        {
            if (documentId == Guid.Empty)
            {
                throw new ArgumentException("Document ID cannot be empty.", nameof(documentId));
            }

            if (weddingId == Guid.Empty)
            {
                throw new ArgumentException("Wedding ID cannot be empty.", nameof(weddingId));
            }
            
            if (supplierId == Guid.Empty)
            {
                throw new ArgumentException("Supplier ID cannot be empty.", nameof(supplierId));
            }

            var document = await _supplierDocumentRepository.GetByIdAsync(documentId);

            if (document == null)
            {
                throw new KeyNotFoundException($"Document with ID {documentId} not found.");
            }

            // Archived documents are excluded from active downloads.
            if (document.IsArchived)
            {
                throw new InvalidOperationException($"Document with ID {documentId} is archived and cannot be downloaded.");
            }

            // Verify both wedding scoping (including archived suppliers for read-only download) and supplier ownership to prevent cross-supplier IDOR access.
            var supplierExists = await _supplierRepository.ExistsAsync(supplierId, weddingId, includeArchived: true);
            if (!supplierExists)
            {
                throw new KeyNotFoundException($"Supplier with ID {supplierId} not found.");
            }

            var documentBelongsToSupplier = document.SupplierId == supplierId;
            if (!documentBelongsToSupplier)
            {
                throw new InvalidOperationException($"Document with ID {documentId} does not belong to supplier with ID {supplierId}.");
            }

            return await _fileStorage.DownloadAsync(document.StorageKey);
        }

        /// <summary>
        /// Soft-archives a supplier document after verifying supplier and wedding ownership.
        /// </summary>
        public async Task ArchiveSupplierDocumentAsync(Guid documentId, Guid supplierId, Guid weddingId)
        {
            if (documentId == Guid.Empty)
            {
                throw new ArgumentException("Document ID cannot be empty.", nameof(documentId));
            }

            if (supplierId == Guid.Empty)
            {
                throw new ArgumentException("Supplier ID cannot be empty.", nameof(supplierId));
            }

            if (weddingId == Guid.Empty)
            {
                throw new ArgumentException("Wedding ID cannot be empty.", nameof(weddingId));
            }

            var supplierExists = await _supplierRepository.ExistsAsync(supplierId, weddingId);
            if (!supplierExists)
            {
                throw new KeyNotFoundException($"Supplier with ID {supplierId} not found.");
            }

            var document = await _supplierDocumentRepository.GetByIdAsync(documentId);
            if (document == null)
            {
                throw new KeyNotFoundException($"Document with ID {documentId} not found.");
            }

            if (document.SupplierId != supplierId)
            {
                throw new InvalidOperationException($"Document with ID {documentId} does not belong to supplier with ID {supplierId}.");
            }

            document.Archive();
            await _supplierDocumentRepository.SoftDeleteAsync(document);
        }
    }
}