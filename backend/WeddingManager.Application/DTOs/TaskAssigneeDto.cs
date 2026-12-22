namespace WeddingManager.Application.DTOs;

public class TaskAssigneeDto
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool HasProfileImage { get; set; }
}
