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
        private readonly IRequestDiagnostics _diagnostics;
        private readonly ILogger<SupplierDocumentService> _logger;

        public SupplierDocumentService(
            ISupplierDocumentRepository supplierDocumentRepository,
            IFileStorage fileStorage,
            ISupplierRepository supplierRepository,
            IRequestDiagnostics diagnostics,
            ILogger<SupplierDocumentService> logger)
        {
            _supplierDocumentRepository = supplierDocumentRepository;
            _fileStorage = fileStorage;
            _supplierRepository = supplierRepository;
            _diagnostics = diagnostics;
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

            _diagnostics.Record(
                "SupplierDocumentUploadStarted",
                "Starting supplier document upload flow.",
                new { entity = "SupplierDocument", supplierId, weddingId, contentType, documentType = documentType?.ToString() });

            _diagnostics.Record(
                "AwsUploadStarted",
                "Uploading supplier document to S3.",
                new { entity = "SupplierDocument", supplierId, weddingId, storageKey = key, contentType });

            string storageKey;
            try
            {
                storageKey = await _fileStorage.UploadAsync(file, key, contentType);
                _diagnostics.Record(
                    "AwsUploadCompleted",
                    "Uploaded supplier document to S3.",
                    new { entity = "SupplierDocument", supplierId, weddingId, storageKey });
            }
            catch (Exception ex)
            {
                _diagnostics.Record(
                    "AwsUploadFailed",
                    "S3 upload failed for supplier document.",
                    new { entity = "SupplierDocument", supplierId, weddingId, storageKey = key, exceptionType = ex.GetType().Name });
                throw;
            }

            _diagnostics.Record(
                "DatabaseSaveStarted",
                "Persisting supplier document metadata to PostgreSQL.",
                new { entity = "SupplierDocument", supplierId, weddingId, storageKey, transactionStatus = "Pending" });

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
                _diagnostics.Record(
                    "DatabaseSaveCompleted",
                    "Supplier document metadata committed to PostgreSQL.",
                    new { entity = "SupplierDocument", entityId = savedDocument.Id, supplierId, weddingId, transactionStatus = "Committed" });

                return savedDocument;
            }
            catch (Exception ex)
            {
                _diagnostics.Record(
                    "DatabaseSaveFailed",
                    "Failed to persist supplier document metadata to PostgreSQL.",
                    new { entity = "SupplierDocument", supplierId, weddingId, storageKey, transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });

                _diagnostics.Record(
                    "CompensatingS3DeleteStarted",
                    "Deleting orphaned S3 supplier document after DB failure.",
                    new { entity = "SupplierDocument", supplierId, weddingId, storageKey });

                try
                {
                    // If saving to the database fails, delete the uploaded file from storage
                    await _fileStorage.DeleteAsync(storageKey);
                    _diagnostics.Record(
                        "CompensatingS3DeleteCompleted",
                        "Deleted orphaned S3 supplier document after DB failure.",
                        new { entity = "SupplierDocument", supplierId, weddingId, storageKey });
                }
                catch (Exception cleanupException)
                {
                    _diagnostics.Record(
                        "CompensatingS3DeleteFailed",
                        "Failed to delete orphaned S3 supplier document after DB failure.",
                        new { entity = "SupplierDocument", supplierId, weddingId, storageKey, exceptionType = cleanupException.GetType().Name });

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

            _diagnostics.Record(
                "AwsDownloadStarted",
                "Downloading supplier document from S3.",
                new { entity = "SupplierDocument", entityId = documentId, supplierId, weddingId, storageKey = document.StorageKey });

            try
            {
                var storedFile = await _fileStorage.DownloadAsync(document.StorageKey);
                _diagnostics.Record(
                    "AwsDownloadCompleted",
                    "Downloaded supplier document from S3.",
                    new { entity = "SupplierDocument", entityId = documentId, supplierId, weddingId });
                return storedFile;
            }
            catch (Exception ex)
            {
                _diagnostics.Record(
                    "AwsDownloadFailed",
                    "Failed to download supplier document from S3.",
                    new { entity = "SupplierDocument", entityId = documentId, supplierId, weddingId, storageKey = document.StorageKey, exceptionType = ex.GetType().Name });
                throw;
            }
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

            _diagnostics.Record(
                "DatabaseSaveStarted",
                "Archiving supplier document in PostgreSQL.",
                new { entity = "SupplierDocument", entityId = documentId, supplierId, weddingId, operation = "ArchiveSupplierDocument", transactionStatus = "Pending" });

            try
            {
                document.Archive();
                await _supplierDocumentRepository.SoftDeleteAsync(document);
                _diagnostics.Record(
                    "DatabaseSaveCompleted",
                    "Supplier document archive committed.",
                    new { entity = "SupplierDocument", entityId = documentId, supplierId, weddingId, operation = "ArchiveSupplierDocument", transactionStatus = "Committed" });
            }
            catch (Exception ex)
            {
                _diagnostics.Record(
                    "DatabaseSaveFailed",
                    "Failed to archive supplier document in PostgreSQL.",
                    new { entity = "SupplierDocument", entityId = documentId, supplierId, weddingId, operation = "ArchiveSupplierDocument", transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
                throw;
            }
        }
    }
}