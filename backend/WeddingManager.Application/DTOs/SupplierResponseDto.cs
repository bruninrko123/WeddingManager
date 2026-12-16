using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.DTOs
{
    public class SupplierResponseDto
    {
        public Guid Id { get; set; }
        public Guid WeddingId { get; set; }
        public string? Name { get; set; }
        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }
        public string? Description { get; set; }
        public SupplierStatus Status { get; set; } = SupplierStatus.Researching;
        public SupplierCategory Category { get; set; } = SupplierCategory.Other;
        public DateTime CreatedAt { get; set; }
        public bool IsArchived { get; set; }
        public DateTime? ArchivedAt { get; set; }
        public List<SupplierDocumentDto> Documents { get; set; } = new();
    }
}
