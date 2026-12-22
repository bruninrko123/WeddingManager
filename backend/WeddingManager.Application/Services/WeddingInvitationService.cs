using System.Net.Mail;
using Microsoft.Extensions.Logging;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Email;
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
/// Manages email-locked wedding invitations (create, list pending, resend, revoke, preview, and accept).
/// </summary>
public class WeddingInvitationService
{
    private readonly IWeddingInvitationRepository _invitationRepository;
    private readonly IWeddingUserRepository _weddingUserRepository;
    private readonly IWeddingRepository _weddingRepository;
    private readonly IUserRepository _userRepository;
    private readonly IEmailTemplateRenderer _emailTemplateRenderer;
    private readonly IEmailSender _emailSender;
    private readonly AppSettings _appSettings;
    private readonly IRequestDiagnostics _diagnostics;
    private readonly ILogger<WeddingInvitationService> _logger;

    public WeddingInvitationService(
        IWeddingInvitationRepository invitationRepository,
        IWeddingUserRepository weddingUserRepository,
        IWeddingRepository weddingRepository,
        IUserRepository userRepository,
        IEmailTemplateRenderer emailTemplateRenderer,
        IEmailSender emailSender,
        AppSettings appSettings,
        IRequestDiagnostics diagnostics,
        ILogger<WeddingInvitationService> logger)
    {
        _invitationRepository = invitationRepository;
        _weddingUserRepository = weddingUserRepository;
        _weddingRepository = weddingRepository;
        _userRepository = userRepository;
        _emailTemplateRenderer = emailTemplateRenderer;
        _emailSender = emailSender;
        _appSettings = appSettings;
        _diagnostics = diagnostics;
        _logger = logger;
    }

    /// <summary>
    /// Lists active, unexpired pending invitations for a wedding.
    /// </summary>
    public async Task<IEnumerable<WeddingInvitationDto>> GetPendingInvitationsAsync(Guid weddingId)
    {
        var invitations = await _invitationRepository.GetPendingByWeddingIdAsync(weddingId);
        return invitations.Select(i => MapToDto(i, inviteUrl: null, emailDelivered: null));
    }

    /// <summary>
    /// Creates an email-locked invitation, sends the invite email, and returns a copyable invite link.
    /// </summary>
    public async Task<WeddingInvitationDto> CreateInvitationAsync(
        Guid weddingId,
        Guid actorUserId,
        CreateWeddingInvitationDto dto,
        CancellationToken cancellationToken = default)
    {
        if (dto == null)
        {
            throw new ValidationException("Invitation details are required.");
        }

        if (string.IsNullOrWhiteSpace(dto.Email) || !MailAddress.TryCreate(dto.Email.Trim(), out _))
        {
            throw new ValidationException("Please enter a valid email address.");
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

        var wedding = await _weddingRepository.GetByIdAsync(weddingId);
        if (wedding == null)
        {
            throw new NotFoundException("Wedding not found.");
        }

        var normalizedEmail = dto.Email.Trim().ToLowerInvariant();
        var existingUser = await _userRepository.GetByEmailAsync(normalizedEmail);
        if (existingUser != null)
        {
            var existingMembership = await _weddingUserRepository.GetMembershipAsync(existingUser.Id, weddingId);
            if (existingMembership != null)
            {
                throw new ConflictException("User is already a member of this wedding.");
            }
        }

        var existingInvite = await _invitationRepository.GetActiveByWeddingAndEmailAsync(weddingId, normalizedEmail);
        if (existingInvite != null)
        {
            throw new ConflictException("An active invitation already exists for this email. Use Resend instead.");
        }

        var rawToken = TokenSecurityHelper.GenerateUrlSafeToken();
        var tokenHash = TokenSecurityHelper.ComputeSha256Hex(rawToken);
        var now = DateTime.UtcNow;

        var actorUser = await _userRepository.GetByIdAsync(actorUserId);
        var emailLanguage =
            SupportedLanguages.TryNormalize(existingUser?.PreferredLanguage) ??
            SupportedLanguages.TryNormalize(wedding.DefaultLanguage) ??
            SupportedLanguages.TryNormalize(actorUser?.PreferredLanguage) ??
            SupportedLanguages.Default;
        var inviterName = actorUser?.Name ?? GetFallbackInviterName(emailLanguage);

        var invitation = new WeddingInvitation
        {
            Id = Guid.NewGuid(),
            WeddingId = weddingId,
            Email = normalizedEmail,
            Role = dto.Role,
            InvitedByUserId = actorUserId,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = now.AddDays(7)
        };

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Persisting wedding invitation to PostgreSQL.",
            new { entity = "WeddingInvitation", entityId = invitation.Id, weddingId, role = dto.Role.ToString(), transactionStatus = "Pending" });

        try
        {
            await _invitationRepository.AddAsync(invitation);
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Wedding invitation committed to PostgreSQL.",
                new { entity = "WeddingInvitation", entityId = invitation.Id, weddingId, transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to persist wedding invitation to PostgreSQL.",
                new { entity = "WeddingInvitation", entityId = invitation.Id, weddingId, transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }

        invitation.Wedding = wedding;
        if (actorUser != null)
        {
            invitation.InvitedByUser = actorUser;
        }

        var inviteUrl = BuildInviteUrl(rawToken);
        var emailDelivered = await TrySendInvitationEmailAsync(
            normalizedEmail,
            wedding.Name,
            inviterName,
            dto.Role,
            inviteUrl,
            emailLanguage,
            cancellationToken);

        return MapToDto(invitation, inviteUrl, emailDelivered);
    }

    /// <summary>
    /// Rotates an invitation's token, extends its 7-day expiry, and resends the invite email.
    /// </summary>
    public async Task<WeddingInvitationDto> ResendInvitationAsync(
        Guid weddingId,
        Guid invitationId,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        var invitation = await _invitationRepository.GetByIdAndWeddingIdAsync(invitationId, weddingId);
        if (invitation == null)
        {
            throw new NotFoundException("Invitation not found.");
        }

        if (invitation.AcceptedAt != null || invitation.RevokedAt != null)
        {
            throw new ConflictException("Only pending invitations can be resent.");
        }

        var actor = await _weddingUserRepository.GetMembershipAsync(actorUserId, weddingId);
        if (actor == null || !WeddingRolePermissions.CanManageTargetRole(actor.Role, invitation.Role))
        {
            throw new ForbiddenException("You do not have permission to resend this invitation.");
        }

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Rotating invitation token hash and extending expiry.",
            new { entity = "WeddingInvitation", entityId = invitationId, weddingId, operation = "ResendInvitation", transactionStatus = "Pending" });

        try
        {
            var rawToken = TokenSecurityHelper.GenerateUrlSafeToken();
            invitation.TokenHash = TokenSecurityHelper.ComputeSha256Hex(rawToken);
            invitation.ExpiresAt = DateTime.UtcNow.AddDays(7);
            await _invitationRepository.SaveChangesAsync();

            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Rotated invitation token hash committed.",
                new { entity = "WeddingInvitation", entityId = invitationId, weddingId, operation = "ResendInvitation", transactionStatus = "Committed" });

            var recipientUser = await _userRepository.GetByEmailAsync(invitation.Email);
            var actorUser = await _userRepository.GetByIdAsync(actorUserId);
            var emailLanguage =
                SupportedLanguages.TryNormalize(recipientUser?.PreferredLanguage) ??
                SupportedLanguages.TryNormalize(invitation.Wedding?.DefaultLanguage) ??
                SupportedLanguages.TryNormalize(actorUser?.PreferredLanguage) ??
                SupportedLanguages.TryNormalize(invitation.InvitedByUser?.PreferredLanguage) ??
                SupportedLanguages.Default;
            var inviteUrl = BuildInviteUrl(rawToken);
            var weddingName = invitation.Wedding?.Name ?? "a wedding";
            var inviterName = invitation.InvitedByUser?.Name ?? GetFallbackInviterName(emailLanguage);
            var emailDelivered = await TrySendInvitationEmailAsync(
                invitation.Email,
                weddingName,
                inviterName,
                invitation.Role,
                inviteUrl,
                emailLanguage,
                cancellationToken);

            return MapToDto(invitation, inviteUrl, emailDelivered);
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to rotate invitation token hash.",
                new { entity = "WeddingInvitation", entityId = invitationId, weddingId, operation = "ResendInvitation", transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }
    }

    /// <summary>
    /// Revokes a pending invitation so its token can no longer be accepted.
    /// </summary>
    public async Task RevokeInvitationAsync(Guid weddingId, Guid invitationId, Guid actorUserId)
    {
        var invitation = await _invitationRepository.GetByIdAndWeddingIdAsync(invitationId, weddingId);
        if (invitation == null)
        {
            throw new NotFoundException("Invitation not found.");
        }

        if (invitation.AcceptedAt != null || invitation.RevokedAt != null)
        {
            throw new ConflictException("This invitation is no longer active.");
        }

        var actor = await _weddingUserRepository.GetMembershipAsync(actorUserId, weddingId);
        if (actor == null || !WeddingRolePermissions.CanManageTargetRole(actor.Role, invitation.Role))
        {
            throw new ForbiddenException("You do not have permission to revoke this invitation.");
        }

        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Revoking wedding invitation in PostgreSQL.",
            new { entity = "WeddingInvitation", entityId = invitationId, weddingId, operation = "RevokeInvitation", transactionStatus = "Pending" });

        try
        {
            invitation.RevokedAt = DateTime.UtcNow;
            await _invitationRepository.SaveChangesAsync();
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Wedding invitation revocation committed.",
                new { entity = "WeddingInvitation", entityId = invitationId, weddingId, operation = "RevokeInvitation", transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to revoke wedding invitation.",
                new { entity = "WeddingInvitation", entityId = invitationId, weddingId, operation = "RevokeInvitation", transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }
    }

    /// <summary>
    /// Returns public metadata for an invitation link without modifying state.
    /// </summary>
    public async Task<InvitationPreviewDto> PreviewInvitationAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new NotFoundException("Invitation not found.");
        }

        var tokenHash = TokenSecurityHelper.ComputeSha256Hex(token.Trim());
        var invitation = await _invitationRepository.GetByTokenHashAsync(tokenHash);
        if (invitation == null)
        {
            throw new NotFoundException("Invitation not found.");
        }

        var status = invitation.AcceptedAt != null
            ? "Accepted"
            : invitation.RevokedAt != null
                ? "Revoked"
                : invitation.ExpiresAt <= DateTime.UtcNow
                    ? "Expired"
                    : "Pending";

        var hasExistingAccount = await _userRepository.EmailExistsAsync(invitation.Email);

        return new InvitationPreviewDto
        {
            WeddingName = invitation.Wedding?.Name ?? "Wedding Workspace",
            InviterName = invitation.InvitedByUser?.Name ?? "A collaborator",
            InvitedEmail = invitation.Email,
            Role = invitation.Role,
            ExpiresAt = invitation.ExpiresAt,
            Status = status,
            HasExistingAccount = hasExistingAccount,
            DefaultLanguage = SupportedLanguages.NormalizeOrDefault(invitation.Wedding?.DefaultLanguage)
        };
    }

    /// <summary>
    /// Accepts a pending invitation for the authenticated user, strictly enforcing the invited email.
    /// </summary>
    public async Task<AcceptInvitationResponseDto> AcceptInvitationAsync(string token, Guid userId)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new ValidationException("Invitation token is required.");
        }

        var tokenHash = TokenSecurityHelper.ComputeSha256Hex(token.Trim());
        var invitation = await _invitationRepository.GetByTokenHashAsync(tokenHash);
        if (invitation == null)
        {
            throw new NotFoundException("Invitation not found.");
        }

        if (invitation.AcceptedAt != null)
        {
            throw new ConflictException("This invitation has already been accepted.");
        }

        if (invitation.RevokedAt != null)
        {
            throw new ConflictException("This invitation has been revoked.");
        }

        if (invitation.ExpiresAt <= DateTime.UtcNow)
        {
            throw new ConflictException("This invitation has expired.");
        }

        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null)
        {
            throw new NotFoundException("User not found.");
        }

        if (!string.Equals(user.Email, invitation.Email, StringComparison.OrdinalIgnoreCase))
        {
            throw new ForbiddenException("This invitation was sent to a different email address.");
        }

        var existingMembership = await _weddingUserRepository.GetMembershipAsync(user.Id, invitation.WeddingId);
        if (existingMembership != null)
        {
            throw new ConflictException("You are already a member of this wedding.");
        }

        invitation.AcceptedAt = DateTime.UtcNow;

        var membership = new WeddingUser
        {
            UserId = user.Id,
            WeddingId = invitation.WeddingId,
            Role = invitation.Role,
            JoinedAt = DateTime.UtcNow
        };

        // AddAsync calls SaveChangesAsync on the shared scoped AppDbContext, persisting AcceptedAt too.
        _diagnostics.Record(
            "DatabaseSaveStarted",
            "Accepting invitation and creating WeddingUser membership.",
            new { entity = "WeddingInvitation", entityId = invitation.Id, weddingId = invitation.WeddingId, userId, role = invitation.Role.ToString(), transactionStatus = "Pending" });

        try
        {
            await _weddingUserRepository.AddAsync(membership);
            await _invitationRepository.SaveChangesAsync();
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                "Invitation acceptance and membership committed.",
                new { entity = "WeddingInvitation", entityId = invitation.Id, weddingId = invitation.WeddingId, userId, transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                "Failed to persist invitation acceptance.",
                new { entity = "WeddingInvitation", entityId = invitation.Id, weddingId = invitation.WeddingId, userId, transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }

        return new AcceptInvitationResponseDto
        {
            WeddingId = invitation.WeddingId,
            Role = invitation.Role
        };
    }

    private string BuildInviteUrl(string rawToken)
    {
        return $"{_appSettings.GetNormalizedFrontendUrl()}/invite?token={Uri.EscapeDataString(rawToken)}";
    }

    private async Task<bool> TrySendInvitationEmailAsync(
        string recipientEmail,
        string weddingName,
        string inviterName,
        WeddingRole role,
        string inviteUrl,
        string emailLanguage,
        CancellationToken cancellationToken)
    {
        _diagnostics.Record(
            "EmailDeliveryStarted",
            "Rendering and sending wedding invitation email.",
            new { operation = "SendInvitationEmail", role = role.ToString(), language = emailLanguage });

        try
        {
            var renderedEmail = await _emailTemplateRenderer.RenderAsync(
                new WeddingInvitationEmailTemplate(
                    inviterName,
                    weddingName,
                    WeddingInvitationEmailTemplate.GetLocalizedRoleName(role, emailLanguage),
                    recipientEmail,
                    inviteUrl,
                    Language: emailLanguage),
                cancellationToken);

            await _emailSender.SendAsync(
                recipientEmail,
                renderedEmail.Subject,
                renderedEmail.HtmlBody,
                renderedEmail.PlainTextBody,
                cancellationToken);

            _diagnostics.Record(
                "EmailDeliveryCompleted",
                "Wedding invitation email delivered.",
                new { operation = "SendInvitationEmail", role = role.ToString() });
            return true;
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "EmailDeliveryFailed",
                "Wedding invitation email delivery failed; returning copyable link fallback.",
                new { operation = "SendInvitationEmail", exceptionType = ex.GetType().Name });

            _logger.LogWarning(
                ex,
                "Failed to deliver wedding invitation email to {RecipientEmail} for wedding {WeddingName}. Returning copyable invite URL.",
                recipientEmail,
                weddingName);
            return false;
        }
    }

    private static string GetFallbackInviterName(string language) => language switch
    {
        SupportedLanguages.PortugueseBrazil => "Um colaborador",
        SupportedLanguages.Spanish => "Un colaborador",
        _ => "A collaborator"
    };

    private static WeddingInvitationDto MapToDto(
        WeddingInvitation invitation,
        string? inviteUrl,
        bool? emailDelivered)
    {
        return new WeddingInvitationDto
        {
            Id = invitation.Id,
            WeddingId = invitation.WeddingId,
            Email = invitation.Email,
            Role = invitation.Role,
            InvitedByName = invitation.InvitedByUser?.Name ?? string.Empty,
            CreatedAt = invitation.CreatedAt,
            ExpiresAt = invitation.ExpiresAt,
            InviteUrl = inviteUrl,
            EmailDelivered = emailDelivered
        };
    }
}
