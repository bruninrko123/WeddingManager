using WeddingManager.Application.DTOs;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;
using WeddingManager.Domain.Security;

namespace WeddingManager.Application.Services;

/// <summary>
/// Manages wedding memberships while enforcing role hierarchy and last-owner protection.
/// </summary>
public class WeddingMemberService
{
    private readonly IWeddingUserRepository _weddingUserRepository;
    private readonly IUserRepository _userRepository;
    private readonly IWeddingTaskRepository _weddingTaskRepository;
    private readonly IRequestDiagnostics _diagnostics;

    public WeddingMemberService(
        IWeddingUserRepository weddingUserRepository,
        IUserRepository userRepository,
        IWeddingTaskRepository weddingTaskRepository,
        IRequestDiagnostics diagnostics)
    {
        _weddingUserRepository = weddingUserRepository;
        _userRepository = userRepository;
        _weddingTaskRepository = weddingTaskRepository;
        _diagnostics = diagnostics;
    }

    /// <summary>
    /// Lists all wedding members sorted by role hierarchy, then join date.
    /// </summary>
    public async Task<IEnumerable<WeddingMemberDto>> GetMembersAsync(Guid weddingId)
    {
        var memberships = await _weddingUserRepository.GetMembersByWeddingIdAsync(weddingId);
        // Ordering by WeddingRole relies on enum values (Owner=1 .. Member=4).
        return memberships
            .OrderBy(m => m.Role)
            .ThenBy(m => m.JoinedAt)
            .Select(MapToDto);
    }

    /// <summary>
    /// Adds an existing registered user to a wedding if the actor is allowed to assign the requested role.
    /// </summary>
    public async Task<WeddingMemberDto> AddMemberAsync(Guid weddingId, Guid actorUserId, AddWeddingMemberDto dto)
    {
        if (dto == null)
        {
            throw new ValidationException("Member details are required.");
        }

        if (string.IsNullOrWhiteSpace(dto.Email))
        {
            throw new ValidationException("Member email is required.");
        }

        if (!Enum.IsDefined(dto.Role))
        {
            throw new ValidationException("Invalid role.");
        }

        var actor = await _weddingUserRepository.GetMembershipAsync(actorUserId, weddingId);
        if (actor == null || !WeddingRolePermissions.CanManageTargetRole(actor.Role, dto.Role))
        {
            throw new ForbiddenException("You do not have permission to assign this role.");
        }

        var normalizedEmail = dto.Email.Trim().ToLowerInvariant();
        var targetUser = await _userRepository.GetByEmailAsync(normalizedEmail);
        if (targetUser == null)
        {
            throw new NotFoundException("No registered user was found with that email.");
        }

        var existingMembership = await _weddingUserRepository.GetMembershipAsync(targetUser.Id, weddingId);
        if (existingMembership != null)
        {
            throw new ConflictException("User is already a member of this wedding.");
        }

        var membership = new WeddingUser
        {
            UserId = targetUser.Id,
            WeddingId = weddingId,
            Role = dto.Role,
            JoinedAt = DateTime.UtcNow,
            User = targetUser
        };

        await ExecuteMembershipOperationAsync(
            weddingId,
            targetUser.Id,
            actorUserId,
            "AddMember",
            "Adding wedding member.",
            () => _weddingUserRepository.AddAsync(membership),
            role: dto.Role.ToString());
        return MapToDto(membership);
    }

    /// <summary>
    /// Updates a member's role after verifying hierarchy permissions and preserving at least one owner.
    /// </summary>
    public async Task<WeddingMemberDto> UpdateMemberRoleAsync(
        Guid weddingId,
        Guid targetUserId,
        Guid actorUserId,
        UpdateWeddingMemberRoleDto dto)
    {
        if (dto == null)
        {
            throw new ValidationException("Member role details are required.");
        }

        if (!Enum.IsDefined(dto.Role))
        {
            throw new ValidationException("Invalid role.");
        }

        var actor = await _weddingUserRepository.GetMembershipAsync(actorUserId, weddingId);
        var target = await _weddingUserRepository.GetMembershipAsync(targetUserId, weddingId);
        if (target == null)
        {
            throw new NotFoundException("Wedding member not found.");
        }

        // Actor must be allowed to manage both the member's current role and the new target role.
        if (actor == null ||
            !WeddingRolePermissions.CanManageTargetRole(actor.Role, target.Role) ||
            !WeddingRolePermissions.CanManageTargetRole(actor.Role, dto.Role))
        {
            throw new ForbiddenException("You do not have permission to update this member's role.");
        }

        // Prevent leaving a wedding without any Owner.
        if (target.Role == WeddingRole.Owner && dto.Role != WeddingRole.Owner)
        {
            var ownerCount = await _weddingUserRepository.CountOwnersAsync(weddingId);
            if (ownerCount <= 1)
            {
                throw new ConflictException("Cannot demote the last owner.");
            }
        }

        var previousRole = target.Role;
        target.Role = dto.Role;
        await ExecuteMembershipOperationAsync(
            weddingId,
            targetUserId,
            actorUserId,
            "UpdateMemberRole",
            "Updating wedding member role.",
            () => _weddingUserRepository.UpdateAsync(target),
            previousRole: previousRole.ToString(),
            newRole: dto.Role.ToString());
        return MapToDto(target);
    }

    /// <summary>
    /// Removes a member from a wedding (self-removal is permitted), blocking removal of the last owner.
    /// </summary>
    public async Task RemoveMemberAsync(Guid weddingId, Guid targetUserId, Guid actorUserId)
    {
        var actor = await _weddingUserRepository.GetMembershipAsync(actorUserId, weddingId);
        var target = await _weddingUserRepository.GetMembershipAsync(targetUserId, weddingId);
        if (target == null)
        {
            throw new NotFoundException("Wedding member not found.");
        }

        // Any member may leave voluntarily; removing someone else requires role-hierarchy authority.
        if (targetUserId != actorUserId)
        {
            if (actor == null || !WeddingRolePermissions.CanManageTargetRole(actor.Role, target.Role))
            {
                throw new ForbiddenException("You do not have permission to remove this member.");
            }
        }

        // Keep at least one Owner so the wedding cannot become unmanageable.
        if (target.Role == WeddingRole.Owner)
        {
            var ownerCount = await _weddingUserRepository.CountOwnersAsync(weddingId);
            if (ownerCount <= 1)
            {
                throw new ConflictException("Cannot remove the last owner.");
            }
        }

        await ExecuteMembershipOperationAsync(
            weddingId,
            targetUserId,
            actorUserId,
            "RemoveMember",
            "Removing wedding member.",
            async () =>
            {
                await _weddingUserRepository.RemoveAsync(target);
                await _weddingTaskRepository.RemoveUserFromWeddingTasksAsync(weddingId, targetUserId);
            });
    }

    private async Task ExecuteMembershipOperationAsync(
        Guid weddingId,
        Guid targetUserId,
        Guid actorUserId,
        string operation,
        string description,
        Func<Task> action,
        string? role = null,
        string? previousRole = null,
        string? newRole = null)
    {
        _diagnostics.Record(
            "DatabaseSaveStarted",
            description,
            new
            {
                entity = "WeddingUser",
                weddingId,
                targetUserId,
                actorUserId,
                operation,
                role,
                previousRole,
                newRole,
                transactionStatus = "Pending"
            });

        try
        {
            await action();
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                $"{operation} committed.",
                new
                {
                    entity = "WeddingUser",
                    weddingId,
                    targetUserId,
                    actorUserId,
                    operation,
                    role,
                    previousRole,
                    newRole,
                    transactionStatus = "Committed"
                });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                $"{operation} failed.",
                new
                {
                    entity = "WeddingUser",
                    weddingId,
                    targetUserId,
                    actorUserId,
                    operation,
                    role,
                    previousRole,
                    newRole,
                    transactionStatus = "RolledBack",
                    exceptionType = ex.GetType().Name
                });
            throw;
        }
    }

    private static WeddingMemberDto MapToDto(WeddingUser membership)
    {
        return new WeddingMemberDto
        {
            UserId = membership.UserId,
            Name = membership.User?.Name ?? string.Empty,
            Email = membership.User?.Email ?? string.Empty,
            Bio = membership.User?.Bio,
            HasProfileImage = !string.IsNullOrWhiteSpace(membership.User?.ProfileImageKey),
            Role = membership.Role,
            JoinedAt = membership.JoinedAt
        };
    }
}
