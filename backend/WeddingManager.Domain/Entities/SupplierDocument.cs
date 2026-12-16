using WeddingManager.Domain.Enums;

namespace WeddingManager.Domain.Entities
{
    /// <summary>
    /// Metadata for a file uploaded to object storage for a supplier (contract, invoice, proposal, etc.).
    /// </summary>
    public class SupplierDocument
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public Guid SupplierId { get; set; }
        public Supplier Supplier { get; set; } = null!;

        public string FileName { get; set; } = string.Empty;
        public string StorageKey { get; set; } = string.Empty;

        public DocumentType? DocumentType { get; set; }

        public DateTime UploadedAt { get; set; }


        public bool IsArchived { get; set; } = false;
        public DateTime? ArchivedAt { get; set; } = null;



     /// <summary>
     /// Soft-deletes the document metadata by marking it archived rather than deleting the record.
     /// </summary>
     public void Archive()
        {
            if (IsArchived)
            {
                throw new InvalidOperationException("Supplier document is already archived.");
            }

            IsArchived = true;
            ArchivedAt = DateTime.UtcNow;
        }
    }
    
    
}