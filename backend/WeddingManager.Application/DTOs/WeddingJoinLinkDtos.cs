using WeddingManager.Domain.Constants;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.DTOs;

public class WeddingShareLinkDto
{
    public Guid WeddingId { get; set; }
    public bool IsEnabled { get; set; }
    public string? ShareUrl { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class ShareLinkPreviewDto
{
    public string WeddingName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public string DefaultLanguage { get; set; } = SupportedLanguages.Default;
}

public class SubmitJoinRequestDto
{
    public string Code { get; set; } = string.Empty;
}

public class JoinRequestSubmissionDto
{
    public Guid RequestId { get; set; }
    public Guid WeddingId { get; set; }
    public string WeddingName { get; set; } = string.Empty;
    public JoinRequestStatus Status { get; set; }
    public DateTime RequestedAt { get; set; }
}

public class WeddingJoinRequestDto
{
    public Guid Id { get; set; }
    public Guid WeddingId { get; set; }
    public Guid UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string UserEmail { get; set; } = string.Empty;
    public bool HasProfileImage { get; set; }
    public JoinRequestStatus Status { get; set; }
    public DateTime RequestedAt { get; set; }
}

public class ApproveJoinRequestDto
{
    public WeddingRole Role { get; set; } = WeddingRole.Member;
}
