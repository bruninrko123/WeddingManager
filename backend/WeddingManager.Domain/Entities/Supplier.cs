

using WeddingManager.Domain.Enums;

namespace WeddingManager.Domain.Entities
{
    /// <summary>
    /// Vendor or service provider linked to a wedding, supporting soft-archiving.
    /// </summary>
    public class Supplier
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid WeddingId { get ; set;}
        public Wedding Wedding { get; set; } = null!;

        public string? Name { get ; set; } = "";
        public string? Email { get; set; } = "";
        public string? PhoneNumber { get; set; } = "";
        public string? Description { get; set; } = "";
        public SupplierStatus Status { get; set; } = SupplierStatus.Researching;
        public SupplierCategory Category { get; set; } = SupplierCategory.Other;


        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public bool IsArchived { get; set; } = false;
        public DateTime? ArchivedAt { get; set; } = null;

        public ICollection<SupplierDocument> SupplierDocuments { get; set; } = new List<SupplierDocument>();

        

        /// <summary>
        /// Soft-deletes the supplier by marking it archived with a UTC timestamp instead of removing the row.
        /// </summary>
        public void Archive()
        {
            if (IsArchived)
            {
                throw new InvalidOperationException("Supplier is already archived.");
            }

            IsArchived = true;
            ArchivedAt = DateTime.UtcNow;
        }
    }
}