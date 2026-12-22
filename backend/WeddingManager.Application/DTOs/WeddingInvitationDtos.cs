using WeddingManager.Domain.Constants;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.DTOs;

public class CreateWeddingInvitationDto
{
    public string Email { get; set; } = string.Empty;
    public WeddingRole Role { get; set; } = WeddingRole.Member;
}

public class WeddingInvitationDto
{
    public Guid Id { get; set; }
    public Guid WeddingId { get; set; }
    public string Email { get; set; } = string.Empty;
    public WeddingRole Role { get; set; }
    public string InvitedByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public string? InviteUrl { get; set; }
    public bool? EmailDelivered { get; set; }
}

public class InvitationPreviewDto
{
    public string WeddingName { get; set; } = string.Empty;
    public string InviterName { get; set; } = string.Empty;
    public string InvitedEmail { get; set; } = string.Empty;
    public WeddingRole Role { get; set; }
    public DateTime ExpiresAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool HasExistingAccount { get; set; }
    public string DefaultLanguage { get; set; } = SupportedLanguages.Default;
}

public class AcceptInvitationRequestDto
{
    public string Token { get; set; } = string.Empty;
}

public class AcceptInvitationResponseDto
{
    public Guid WeddingId { get; set; }
    public WeddingRole Role { get; set; }
}
