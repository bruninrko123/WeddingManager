using WeddingManager.Application.DTOs;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.Options;
using WeddingManager.Application.Security;
using WeddingManager.Domain.Constants;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;
using WeddingManager.Domain.Security;

namespace WeddingManager.Application.Services;

/// <summary>
/// Manages reusable shareable wedding invite links and owner-approved join requests.
/// </summary>
public class WeddingJoinLinkService
{
    private readonly IWeddingRepository _weddingRepository;
    private readonly IWeddingJoinRequestRepository _joinRequestRepository;
    private readonly IWeddingUserRepository _weddingUserRepository;
    private readonly IUserRepository _userRepository;
    private readonly AppSettings _appSettings;
    private readonly IRequestDiagnostics _diagnostics;

    public WeddingJoinLinkService(
        IWeddingRepository weddingRepository,
        IWeddingJoinRequestRepository joinRequestRepository,
        IWeddingUserRepository weddingUserRepository,
        IUserRepository userRepository,
        AppSettings appSettings,
        IRequestDiagnostics diagnostics)
    {
        _weddingRepository = weddingRepository;
        _joinRequestRepository = joinRequestRepository;
        _weddingUserRepository = weddingUserRepository;
        _userRepository = userRepository;
        _appSettings = appSettings;
        _diagnostics = diagnostics;
    }

    /// <summary>
    /// Returns the current shareable link status and copyable URL for a wedding (Owner only).
    /// </summary>
    public async Task<WeddingShareLinkDto> GetShareLinkAsync(Guid weddingId, Guid actorUserId)
    {
        await EnsureOwnerAsync(weddingId, actorUserId, "Only wedding owners can view or manage the shareable invite link.");

        var wedding = await _weddingRepository.GetByIdAsync(weddingId);
        if (wedding == null)
        {
            throw new NotFoundException("Wedding not found.");
        }

        return MapShareLink(wedding);
    }

    /// <summary>
    /// Enables or rotates a wedding's shareable invite link code (Owner only).
    /// </summary>
    public async Task<WeddingShareLinkDto> EnableOrRotateShareLinkAsync(Guid weddingId, Guid actorUserId)
    {
        await EnsureOwnerAsync(weddingId, actorUserId, "Only wedding owners can manage the shareable invite link.");

        var wedding = await _weddingRepository.GetByIdAsync(weddingId);
        if (wedding == null)
        {
            throw new NotFoundException("Wedding not found.");
        }

        var operation = wedding.ShareLinkEnabled ? "RotateShareLink" : "EnableShareLink";
        wedding.ShareLinkCode = TokenSecurityHelper.GenerateUrlSafeToken(24);
        wedding.ShareLinkEnabled = true;
        wedding.ShareLinkUpdatedAt = DateTime.UtcNow;

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Persisting shareable invite link change.",
            new { entity = "Wedding", entityId = weddingId, weddingId, actorUserId, operation, transactionStatus = "Pending" });

        try
        {
            await _weddingRepository.UpdateAsync(wedding);
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Shareable invite link change committed.",
                new { entity = "Wedding", entityId = weddingId, weddingId, actorUserId, operation, transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to persist shareable invite link change.",
                new { entity = "Wedding", entityId = weddingId, weddingId, actorUserId, operation, transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }

        return MapShareLink(wedding);
    }

    /// <summary>
    /// Disables and clears a wedding's shareable invite link code (Owner only).
    /// </summary>
    public async Task DisableShareLinkAsync(Guid weddingId, Guid actorUserId)
    {
        await EnsureOwnerAsync(weddingId, actorUserId, "Only wedding owners can disable the shareable invite link.");

        var wedding = await _weddingRepository.GetByIdAsync(weddingId);
        if (wedding == null)
        {
            throw new NotFoundException("Wedding not found.");
        }

        wedding.ShareLinkEnabled = false;
        wedding.ShareLinkCode = null;
        wedding.ShareLinkUpdatedAt = DateTime.UtcNow;

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Disabling wedding shareable invite link.",
            new { entity = "Wedding", entityId = weddingId, weddingId, actorUserId, operation = "DisableShareLink", transactionStatus = "Pending" });

        try
        {
            await _weddingRepository.UpdateAsync(wedding);
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Wedding shareable invite link disabled.",
                new { entity = "Wedding", entityId = weddingId, weddingId, actorUserId, operation = "DisableShareLink", transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to disable wedding shareable invite link.",
                new { entity = "Wedding", entityId = weddingId, weddingId, actorUserId, operation = "DisableShareLink", transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }
    }

    /// <summary>
    /// Returns minimal public metadata for a shareable invite link without leaking private wedding details.
    /// </summary>
    public async Task<ShareLinkPreviewDto> PreviewShareLinkAsync(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return new ShareLinkPreviewDto
            {
                WeddingName = string.Empty,
                IsActive = false,
                DefaultLanguage = SupportedLanguages.Default
            };
        }

        var wedding = await _weddingRepository.GetByShareLinkCodeAsync(code.Trim());
        if (wedding == null || !wedding.ShareLinkEnabled)
        {
            return new ShareLinkPreviewDto
            {
                WeddingName = string.Empty,
                IsActive = false,
                DefaultLanguage = SupportedLanguages.Default
            };
        }

        return new ShareLinkPreviewDto
        {
            WeddingName = wedding.Name,
            IsActive = true,
            DefaultLanguage = SupportedLanguages.NormalizeOrDefault(wedding.DefaultLanguage)
        };
    }

    /// <summary>
    /// Submits a pending join request for an authenticated user without granting any wedding permissions.
    /// </summary>
    public async Task<JoinRequestSubmissionDto> SubmitJoinRequestAsync(string code, Guid userId)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ValidationException("Invite link code is required.");
        }

        var wedding = await _weddingRepository.GetByShareLinkCodeAsync(code.Trim());
        if (wedding == null || !wedding.ShareLinkEnabled)
        {
            throw new NotFoundException(
                "This invite link is invalid or has been disabled.",
                errorCode: "share_link_inactive",
                title: "Invite link inactive");
        }

        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null)
        {
            throw new NotFoundException("User not found.");
        }

        var existingMembership = await _weddingUserRepository.GetMembershipAsync(user.Id, wedding.Id);
        if (existingMembership != null)
        {
            throw new ConflictException(
                "You are already a member of this wedding.",
                errorCode: "already_member",
                title: "Already a member");
        }

        var existingPending = await _joinRequestRepository.GetPendingByWeddingAndUserAsync(wedding.Id, user.Id);
        if (existingPending != null)
        {
            throw new ConflictException(
                "You already have a pending request to join this wedding.",
                errorCode: "request_already_pending",
                title: "Request already pending");
        }

        var request = new WeddingJoinRequest
        {
            Id = Guid.NewGuid(),
            WeddingId = wedding.Id,
            UserId = user.Id,
            Status = JoinRequestStatus.Pending,
            RequestedAt = DateTime.UtcNow
        };

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Persisting wedding join request.",
            new { entity = "WeddingJoinRequest", entityId = request.Id, weddingId = wedding.Id, userId = user.Id, operation = "SubmitJoinRequest", transactionStatus = "Pending" });

        try
        {
            await _joinRequestRepository.AddAsync(request);
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Wedding join request committed.",
                new { entity = "WeddingJoinRequest", entityId = request.Id, weddingId = wedding.Id, userId = user.Id, operation = "SubmitJoinRequest", transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to persist wedding join request.",
                new { entity = "WeddingJoinRequest", entityId = request.Id, weddingId = wedding.Id, userId = user.Id, operation = "SubmitJoinRequest", transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }

        return new JoinRequestSubmissionDto
        {
            RequestId = request.Id,
            WeddingId = wedding.Id,
            WeddingName = wedding.Name,
            Status = request.Status,
            RequestedAt = request.RequestedAt
        };
    }

    /// <summary>
    /// Lists pending join requests for a wedding (Owner only).
    /// </summary>
    public async Task<IEnumerable<WeddingJoinRequestDto>> GetPendingJoinRequestsAsync(Guid weddingId, Guid actorUserId)
    {
        await EnsureOwnerAsync(weddingId, actorUserId, "Only wedding owners can review join requests.");

        var requests = await _joinRequestRepository.GetPendingByWeddingIdAsync(weddingId);
        return requests.Select(r => new WeddingJoinRequestDto
        {
            Id = r.Id,
            WeddingId = r.WeddingId,
            UserId = r.UserId,
            UserName = r.User?.Name ?? string.Empty,
            UserEmail = r.User?.Email ?? string.Empty,
            HasProfileImage = !string.IsNullOrWhiteSpace(r.User?.ProfileImageKey),
            Status = r.Status,
            RequestedAt = r.RequestedAt
        });
    }

    /// <summary>
    /// Approves a pending join request and creates the requester's membership with the selected role (Owner only).
    /// </summary>
    public async Task<WeddingMemberDto> ApproveJoinRequestAsync(
        Guid weddingId,
        Guid requestId,
        Guid actorUserId,
        ApproveJoinRequestDto? dto)
    {
        var actor = await EnsureOwnerAsync(weddingId, actorUserId, "Only wedding owners can approve join requests.");

        var role = dto?.Role ?? WeddingRole.Member;
        if (!Enum.IsDefined(role))
        {
            throw new ValidationException("Invalid role.");
        }

        if (!WeddingRolePermissions.CanManageTargetRole(actor.Role, role))
        {
            throw new ForbiddenException("You do not have permission to assign this role.");
        }

        var request = await _joinRequestRepository.GetByIdAndWeddingIdAsync(requestId, weddingId);
        if (request == null)
        {
            throw new NotFoundException("Join request not found.");
        }

        if (request.Status != JoinRequestStatus.Pending)
        {
            throw new ConflictException("This join request has already been reviewed.");
        }

        var existingMembership = await _weddingUserRepository.GetMembershipAsync(request.UserId, weddingId);
        if (existingMembership != null)
        {
            throw new ConflictException(
                "User is already a member of this wedding.",
                errorCode: "already_member",
                title: "Already a member");
        }

        var now = DateTime.UtcNow;
        request.Status = JoinRequestStatus.Approved;
        request.ReviewedAt = now;
        request.ReviewedByUserId = actorUserId;
        request.AssignedRole = role;

        var membership = new WeddingUser
        {
            UserId = request.UserId,
            WeddingId = weddingId,
            Role = role,
            JoinedAt = now,
            User = request.User
        };

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Approving join request and creating WeddingUser membership.",
            new { entity = "WeddingJoinRequest", entityId = request.Id, weddingId, targetUserId = request.UserId, actorUserId, role = role.ToString(), operation = "ApproveJoinRequest", transactionStatus = "Pending" });

        try
        {
            await _weddingUserRepository.AddAsync(membership);
            await _joinRequestRepository.SaveChangesAsync();
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Join request approval and membership committed.",
                new { entity = "WeddingJoinRequest", entityId = request.Id, weddingId, targetUserId = request.UserId, actorUserId, role = role.ToString(), operation = "ApproveJoinRequest", transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to approve join request.",
                new { entity = "WeddingJoinRequest", entityId = request.Id, weddingId, targetUserId = request.UserId, actorUserId, role = role.ToString(), operation = "ApproveJoinRequest", transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }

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

    /// <summary>
    /// Rejects a pending join request without granting any wedding access (Owner only).
    /// </summary>
    public async Task RejectJoinRequestAsync(Guid weddingId, Guid requestId, Guid actorUserId)
    {
        await EnsureOwnerAsync(weddingId, actorUserId, "Only wedding owners can reject join requests.");

        var request = await _joinRequestRepository.GetByIdAndWeddingIdAsync(requestId, weddingId);
        if (request == null)
        {
            throw new NotFoundException("Join request not found.");
        }

        if (request.Status != JoinRequestStatus.Pending)
        {
            throw new ConflictException("This join request has already been reviewed.");
        }

        request.Status = JoinRequestStatus.Rejected;
        request.ReviewedAt = DateTime.UtcNow;
        request.ReviewedByUserId = actorUserId;

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Rejecting wedding join request.",
            new { entity = "WeddingJoinRequest", entityId = request.Id, weddingId, targetUserId = request.UserId, actorUserId, operation = "RejectJoinRequest", transactionStatus = "Pending" });

        try
        {
            await _joinRequestRepository.SaveChangesAsync();
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Wedding join request rejection committed.",
                new { entity = "WeddingJoinRequest", entityId = request.Id, weddingId, targetUserId = request.UserId, actorUserId, operation = "RejectJoinRequest", transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to reject wedding join request.",
                new { entity = "WeddingJoinRequest", entityId = request.Id, weddingId, targetUserId = request.UserId, actorUserId, operation = "RejectJoinRequest", transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }
    }

    private async Task<WeddingUser> EnsureOwnerAsync(Guid weddingId, Guid actorUserId, string message)
    {
        var actor = await _weddingUserRepository.GetMembershipAsync(actorUserId, weddingId);
        if (actor == null || actor.Role != WeddingRole.Owner)
        {
            throw new ForbiddenException(message);
        }

        return actor;
    }

    private WeddingShareLinkDto MapShareLink(Wedding wedding)
    {
        var shareUrl = wedding.ShareLinkEnabled && !string.IsNullOrWhiteSpace(wedding.ShareLinkCode)
            ? $"{_appSettings.GetNormalizedFrontendUrl()}/join?code={Uri.EscapeDataString(wedding.ShareLinkCode)}"
            : null;

        return new WeddingShareLinkDto
        {
            WeddingId = wedding.Id,
            IsEnabled = wedding.ShareLinkEnabled,
            ShareUrl = shareUrl,
            UpdatedAt = wedding.ShareLinkUpdatedAt
        };
    }
}
