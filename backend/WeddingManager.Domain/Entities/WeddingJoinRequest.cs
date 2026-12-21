using WeddingManager.Domain.Enums;

namespace WeddingManager.Domain.Entities;

/// <summary>
/// Request submitted by an authenticated user via a wedding's reusable shareable link, awaiting owner approval.
/// </summary>
public class WeddingJoinRequest
{
    public Guid Id { get; set; }
    public Guid WeddingId { get; set; }
    public Guid UserId { get; set; }
    public JoinRequestStatus Status { get; set; } = JoinRequestStatus.Pending;
    public DateTime RequestedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public WeddingRole? AssignedRole { get; set; }

    public Wedding Wedding { get; set; } = null!;
    public User User { get; set; } = null!;
    public User? ReviewedByUser { get; set; }
}
