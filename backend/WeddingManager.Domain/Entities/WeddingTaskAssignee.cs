namespace WeddingManager.Domain.Entities
{
    /// <summary>
    /// Join entity linking a <see cref="WeddingTask"/> to an assigned <see cref="User"/>.
    /// </summary>
    public class WeddingTaskAssignee
    {
        public Guid WeddingTaskId { get; set; }
        public Guid UserId { get; set; }
        public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

        public WeddingTask WeddingTask { get; set; } = null!;
        public User User { get; set; } = null!;
    }
}
