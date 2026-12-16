using WeddingManager.Domain.Enums;

namespace WeddingManager.Domain.Entities;

/// <summary>
/// Photo uploaded to a wedding's shared S3-backed gallery.
/// </summary>
public class WeddingImage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WeddingId { get; set; }
    public Wedding Wedding { get; set; } = null!;

    public Guid UploadedByUserId { get; set; }
    public User UploadedByUser { get; set; } = null!;

    public string FileName { get; set; } = "";
    public string StorageKey { get; set; } = "";
    public string ContentType { get; set; } = "image/jpeg";
    public WeddingImageCategory Category { get; set; } = WeddingImageCategory.Other;
    public string? Caption { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
