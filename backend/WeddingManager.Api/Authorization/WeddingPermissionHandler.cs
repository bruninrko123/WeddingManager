using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Security;

namespace WeddingManager.Api.Authorization;

/// <summary>
/// Evaluates per-wedding authorization policies by resolving the current user's membership and role.
/// </summary>
public class WeddingPermissionHandler : AuthorizationHandler<WeddingPermissionRequirement>
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IWeddingUserRepository _weddingUserRepository;

    public WeddingPermissionHandler(
        IHttpContextAccessor httpContextAccessor,
        IWeddingUserRepository weddingUserRepository)
    {
        _httpContextAccessor = httpContextAccessor;
        _weddingUserRepository = weddingUserRepository;
    }

    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        WeddingPermissionRequirement requirement)
    {
        var userIdValue = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdValue, out var userId))
        {
            return;
        }

        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext == null)
        {
            return;
        }

        if (!TryGetWeddingId(httpContext, out var weddingId))
        {
            return;
        }

        var membership = await _weddingUserRepository.GetMembershipAsync(userId, weddingId);
        if (membership == null)
        {
            return;
        }

        if (WeddingRolePermissions.HasPermission(membership.Role, requirement.Permission))
        {
            context.Succeed(requirement);
        }
    }

    private static bool TryGetWeddingId(HttpContext httpContext, out Guid weddingId)
    {
        weddingId = Guid.Empty;
        var rawWeddingId = httpContext.GetRouteValue("weddingId")?.ToString();

        // Most nested endpoints use {weddingId}; WeddingController routes use {id} instead.
        if (string.IsNullOrEmpty(rawWeddingId))
        {
            var controller = httpContext.GetRouteValue("controller")?.ToString();
            if (string.Equals(controller, "Wedding", StringComparison.OrdinalIgnoreCase))
            {
                rawWeddingId = httpContext.GetRouteValue("id")?.ToString();
            }
        }

        return Guid.TryParse(rawWeddingId, out weddingId) && weddingId != Guid.Empty;
    }
}
