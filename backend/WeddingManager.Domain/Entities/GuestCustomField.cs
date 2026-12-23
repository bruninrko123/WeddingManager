namespace WeddingManager.Domain.Entities;

/// <summary>
/// User-defined per-wedding detail attached to invite groups and usable inside invite messages.
/// </summary>
public class GuestCustomField
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WeddingId { get; set; }
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    public string? DefaultValue { get; set; }
    public int DisplayOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Wedding? Wedding { get; set; }
}
