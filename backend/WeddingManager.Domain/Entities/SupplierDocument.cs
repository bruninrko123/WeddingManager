using WeddingManager.Domain.Enums;

namespace WeddingManager.Domain.Entities
{
    public class SupplierDocument
    {
        public Guid Id {get ;set; } = Guid.NewGuid();

        public Guid SupplierId {get ; set;}
        public Supplier Supplier {get ; set; } = null!;

        public string FileName {get ; set;} = string.Empty;
        public string StorageKey{get ; set;} = string.Empty;

        public DocumentType? DocumentType {get ; set;}

        public DateTime UploadedAt {get ; set;}
    }
}