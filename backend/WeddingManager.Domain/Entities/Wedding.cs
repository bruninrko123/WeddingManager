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

        public bool ConfirmEnabled { get; set; } = true;
        public DateOnly? ConfirmDeadline { get; set; }
        public string? ConfirmMessage { get; set; }
        public bool AllowEditsBeforeDeadline { get; set; } = true;
        public string? DefaultPhoneCountryCode { get; set; }
        public string? InviteMessageTemplate { get; set; }
        public string? ReminderMessageTemplate { get; set; }


        //Collection for WeddingTasks
        public ICollection<WeddingTask> WeddingTasks { get; set; } = new List<WeddingTask>();

        public ICollection<WeddingUser> WeddingUsers { get; set; } = new List<WeddingUser>();

        public ICollection<WeddingImage> WeddingImages { get; set; } = new List<WeddingImage>();

        public ICollection<Expense> Expenses { get; set; } = new List<Expense>();

        public ICollection<WeddingJoinRequest> JoinRequests { get; set; } = new List<WeddingJoinRequest>();

        public ICollection<GuestGroup> GuestGroups { get; set; } = new List<GuestGroup>();

        public ICollection<GuestCustomField> GuestCustomFields { get; set; } = new List<GuestCustomField>();

    }
}