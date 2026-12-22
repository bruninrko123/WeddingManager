namespace WeddingManager.Domain.Entities
{
    /// <summary>
    /// Checklist item scoped to a specific wedding with a due date and completion state.
    /// </summary>
    public class WeddingTask
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public string Title { get; set; } = "";
        public string Description { get; set; } = "";

        public DateOnly? DueDate { get; set; }

        public bool IsCompleted { get; set; } = false;

        public Guid WeddingId { get; set; }

        //navigation property
        public Wedding Wedding { get; set; } = null!;

        public ICollection<WeddingTaskAssignee> Assignees { get; set; } = new List<WeddingTaskAssignee>();


    }
}