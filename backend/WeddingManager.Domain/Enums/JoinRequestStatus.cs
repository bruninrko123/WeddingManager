namespace WeddingManager.Domain.Enums;

/// <summary>
/// Approval lifecycle status for a request submitted via a wedding's shareable join link.
/// </summary>
public enum JoinRequestStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3
}
