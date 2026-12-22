namespace WeddingManager.Application.DTOs
{
    public class UpdateWeddingTaskDto
    {
        public string Title { get; set; } = "";
        public string? Description { get; set; }
        public DateOnly? DueDate { get; set; }

        public bool IsCompleted { get; set; }

        /// <summary>
        /// When null/omitted, existing assignees are preserved. When empty, all assignees are removed.
        /// </summary>
        public List<Guid>? AssigneeUserIds { get; set; }
    }
}