using WeddingManager.Domain.Enums;

namespace WeddingManager.Domain.Entities;

/// <summary>
/// Email-locked, single-use invitation to join a wedding workspace with an assigned role.
/// </summary>
public class WeddingInvitation
{
    public Guid Id { get; set; }
    public Guid WeddingId { get; set; }
    public string Email { get; set; } = string.Empty;
    public WeddingRole Role { get; set; }
    public Guid InvitedByUserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    public Wedding Wedding { get; set; } = null!;
    public User InvitedByUser { get; set; } = null!;
}
