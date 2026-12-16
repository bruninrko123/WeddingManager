using Microsoft.AspNetCore.Authorization;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Api.Authorization;

/// <summary>
/// Authorization requirement carrying the <see cref="WeddingPermission"/> needed for an endpoint.
/// </summary>
public class WeddingPermissionRequirement(WeddingPermission permission) : IAuthorizationRequirement
{
    public WeddingPermission Permission { get; } = permission;
}
