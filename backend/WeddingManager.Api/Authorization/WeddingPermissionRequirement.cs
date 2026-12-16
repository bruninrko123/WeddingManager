using Microsoft.AspNetCore.Authorization;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Api.Authorization;

public class WeddingPermissionRequirement(WeddingPermission permission) : IAuthorizationRequirement
{
    public WeddingPermission Permission { get; } = permission;
}
