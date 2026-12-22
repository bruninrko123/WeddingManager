namespace WeddingManager.Application.DTOs
{
    public class TaskResponseDto
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public DateOnly? DueDate { get; set; }
        public bool IsCompleted { get; set; }
        public Guid WeddingId { get; set; }
        public List<TaskAssigneeDto> Assignees { get; set; } = new();
    }
}