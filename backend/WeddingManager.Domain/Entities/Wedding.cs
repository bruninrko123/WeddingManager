using WeddingManager.Domain.Constants;

namespace WeddingManager.Domain.Entities
{
    /// <summary>
    /// Core wedding aggregate holding event metadata, tasks, and member associations.
    /// </summary>
    public class Wedding
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public string Name { get; set; } = "";
        public DateOnly WeddingDate { get; set; }
        public string Location { get; set; } = "";
        public decimal? PlannedBudget { get; set; }
        public string DefaultLanguage { get; set; } = SupportedLanguages.Default;

        public string? ShareLinkCode { get; set; }
        public bool ShareLinkEnabled { get; set; }
        public DateTime? ShareLinkUpdatedAt { get; set; }


        //Collection for WeddingTasks
        public ICollection<WeddingTask> WeddingTasks { get; set; } = new List<WeddingTask>();

        public ICollection<WeddingUser> WeddingUsers { get; set; } = new List<WeddingUser>();

        public ICollection<WeddingImage> WeddingImages { get; set; } = new List<WeddingImage>();

        public ICollection<Expense> Expenses { get; set; } = new List<Expense>();

        public ICollection<WeddingJoinRequest> JoinRequests { get; set; } = new List<WeddingJoinRequest>();

    }
}