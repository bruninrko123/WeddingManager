using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.DTOs
{
    public class CreateSupplierDto
    {
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";
        public string PhoneNumber { get; set; } = "";
        public string Description { get; set; } = "";
        public SupplierStatus Status { get; set; } = SupplierStatus.Researching;
        public SupplierCategory Category { get; set; } = SupplierCategory.Other;
    }
}