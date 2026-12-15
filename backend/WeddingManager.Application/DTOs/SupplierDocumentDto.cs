using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.DTOs
{
    public class SupplierDocumentDto
    {

        public Guid Id { get; set; }
        public string FileName { get; set; } = string.Empty;

        public DocumentType? DocumentType { get; set; }

        public DateTime UploadedAt { get; set; }
    }
}