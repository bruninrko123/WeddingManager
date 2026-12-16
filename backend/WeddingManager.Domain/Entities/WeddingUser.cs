using WeddingManager.Domain.Enums;

namespace WeddingManager.Domain.Entities
{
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