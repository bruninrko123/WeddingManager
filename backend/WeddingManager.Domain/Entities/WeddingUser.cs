using WeddingManager.Domain.Enums;

namespace WeddingManager.Domain.Entities
{
    /// <summary>
    /// Join entity linking a <see cref="User"/> to a <see cref="Wedding"/> with a per-wedding <see cref="WeddingRole"/>.
    /// </summary>
    public class WeddingUser
    {
        public Guid UserId { get; set; }
        public Guid WeddingId { get; set; }
        public WeddingRole Role { get; set; } = WeddingRole.Member;
        public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
        public User User { get; set; } = null!;
        public Wedding Wedding { get; set; } = null!;


    }
}