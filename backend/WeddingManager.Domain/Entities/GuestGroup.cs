namespace WeddingManager.Domain.Entities;

/// <summary>
/// Represents an invited party or household sharing a single personal confirmation link.
/// </summary>
public class GuestGroup
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WeddingId { get; set; }
    public string Name { get; set; } = "";
    public string? ContactName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Side { get; set; }
    public string ConfirmCode { get; set; } = "";
    public DateTime? InviteSentAt { get; set; }
    public DateTime? LastRespondedAt { get; set; }
    public string? GuestNote { get; set; }
    public Dictionary<string, string> CustomValues { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Wedding? Wedding { get; set; }
    public ICollection<Guest> Guests { get; set; } = new List<Guest>();
}
