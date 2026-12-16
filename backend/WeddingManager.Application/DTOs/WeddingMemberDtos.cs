using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.DTOs;

public class WeddingMemberDto
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Bio { get; set; }
    public bool HasProfileImage { get; set; }
    public WeddingRole Role { get; set; }
    public DateTime JoinedAt { get; set; }
}

public class AddWeddingMemberDto
{
    public string Email { get; set; } = string.Empty;
    public WeddingRole Role { get; set; } = WeddingRole.Member;
}

public class UpdateWeddingMemberRoleDto
{
    public WeddingRole Role { get; set; }
}
