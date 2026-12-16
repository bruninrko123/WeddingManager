using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.DTOs;

public class WeddingImageResponseDto
{
    public Guid Id { get; set; }
    public Guid WeddingId { get; set; }
    public string FileName { get; set; } = "";
    public WeddingImageCategory Category { get; set; }
    public string? Caption { get; set; }
    public DateTime UploadedAt { get; set; }
    public Guid UploadedByUserId { get; set; }
    public string UploadedByName { get; set; } = "";
    public bool UploadedByHasProfileImage { get; set; }
}
