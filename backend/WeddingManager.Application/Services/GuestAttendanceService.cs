using System.Text.RegularExpressions;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Helpers;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.Security;
using WeddingManager.Domain.Constants;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.Services;

/// <summary>
/// Manages wedding guest groups, individual guests, custom message fields, attendance settings,
/// and anonymous confirmation links.
/// </summary>
public partial class GuestAttendanceService
{
    private readonly IGuestGroupRepository _groupRepository;
    private readonly IGuestCustomFieldRepository _customFieldRepository;
    private readonly IWeddingRepository _weddingRepository;
    private readonly IRequestDiagnostics _diagnostics;

    public GuestAttendanceService(
        IGuestGroupRepository groupRepository,
        IGuestCustomFieldRepository customFieldRepository,
        IWeddingRepository weddingRepository,
        IRequestDiagnostics diagnostics)
    {
        _groupRepository = groupRepository;
        _customFieldRepository = customFieldRepository;
        _weddingRepository = weddingRepository;
        _diagnostics = diagnostics;
    }

    public async Task<GuestWorkspaceDto> GetWorkspaceAsync(Guid weddingId)
    {
        var wedding = await GetWeddingOrThrowAsync(weddingId);
        var groups = await _groupRepository.GetAllByWeddingIdAsync(weddingId);
        var customFields = await _customFieldRepository.GetAllByWeddingIdAsync(weddingId);

        return new GuestWorkspaceDto
        {
            Summary = BuildSummary(groups),
            Groups = groups.Select(MapGroup).ToList(),
            CustomFields = customFields.Select(MapCustomField).ToList(),
            Settings = MapSettings(wedding)
        };
    }

    public async Task<GuestGroupResponseDto> CreateGroupAsync(Guid weddingId, CreateGuestGroupDto dto)
    {
        _ = await GetWeddingOrThrowAsync(weddingId);
        var name = ValidateGroupName(dto.Name);
        ValidateGuestInputs(dto.Guests);

        var confirmCode = await GenerateUniqueConfirmCodeAsync();
        var groupId = Guid.NewGuid();
        var group = new GuestGroup
        {
            Id = groupId,
            WeddingId = weddingId,
            Name = name,
            ContactName = TrimOptional(dto.ContactName, 120),
            Phone = TrimOptional(dto.Phone, 40),
            Email = TrimOptional(dto.Email, 256),
            Side = TrimOptional(dto.Side, 60),
            ConfirmCode = confirmCode,
            CustomValues = SanitizeCustomValues(dto.CustomValues),
            CreatedAt = DateTime.UtcNow,
            Guests = dto.Guests.Select((input, index) => new Guest
            {
                Id = Guid.NewGuid(),
                GuestGroupId = groupId,
                FullName = input.IsPlusOne ? (input.FullName?.Trim() ?? string.Empty) : input.FullName.Trim(),
                AgeGroup = input.AgeGroup,
                AttendanceStatus = AttendanceStatus.Pending,
                IsPlusOne = input.IsPlusOne,
                DietaryNotes = TrimOptional(input.DietaryNotes, 300),
                DisplayOrder = index
            }).ToList()
        };

        await ExecuteDbAsync(
            group.Id,
            weddingId,
            "CreateGuestGroup",
            "Persisting new guest group.",
            () => _groupRepository.AddAsync(group));

        return MapGroup(group);
    }

    public async Task<GuestGroupResponseDto> UpdateGroupAsync(Guid weddingId, Guid groupId, UpdateGuestGroupDto dto)
    {
        var group = await _groupRepository.GetByIdAsync(weddingId, groupId)
            ?? throw new NotFoundException("Guest group not found.");

        var name = ValidateGroupName(dto.Name);
        ValidateGuestInputs(dto.Guests);

        group.Name = name;
        group.ContactName = TrimOptional(dto.ContactName, 120);
        group.Phone = TrimOptional(dto.Phone, 40);
        group.Email = TrimOptional(dto.Email, 256);
        group.Side = TrimOptional(dto.Side, 60);
        group.CustomValues = SanitizeCustomValues(dto.CustomValues);

        var existingById = group.Guests.ToDictionary(g => g.Id);
        var keptIds = new HashSet<Guid>();
        var addedGuests = new List<Guest>();

        for (var i = 0; i < dto.Guests.Count; i++)
        {
            var input = dto.Guests[i];
            if (input.Id.HasValue && existingById.TryGetValue(input.Id.Value, out var existing))
            {
                keptIds.Add(existing.Id);
                existing.FullName = input.IsPlusOne ? (input.FullName?.Trim() ?? string.Empty) : input.FullName.Trim();
                existing.AgeGroup = input.AgeGroup;
                existing.IsPlusOne = input.IsPlusOne;
                existing.DietaryNotes = TrimOptional(input.DietaryNotes, 300);
                existing.DisplayOrder = i;
            }
            else
            {
                var created = new Guest
                {
                    Id = Guid.NewGuid(),
                    GuestGroupId = group.Id,
                    FullName = input.IsPlusOne ? (input.FullName?.Trim() ?? string.Empty) : input.FullName.Trim(),
                    AgeGroup = input.AgeGroup,
                    AttendanceStatus = AttendanceStatus.Pending,
                    IsPlusOne = input.IsPlusOne,
                    DietaryNotes = TrimOptional(input.DietaryNotes, 300),
                    DisplayOrder = i
                };
                group.Guests.Add(created);
                addedGuests.Add(created);
            }
        }

        var removedGuests = group.Guests
            .Where(g => !keptIds.Contains(g.Id) && !addedGuests.Contains(g))
            .ToList();

        foreach (var removed in removedGuests)
        {
            group.Guests.Remove(removed);
        }

        await ExecuteDbAsync(
            group.Id,
            weddingId,
            "UpdateGuestGroup",
            "Updating guest group and reconciling guest list.",
            () => _groupRepository.UpdateAsync(group, addedGuests, removedGuests));

        return MapGroup(group);
    }

    public async Task DeleteGroupAsync(Guid weddingId, Guid groupId)
    {
        var group = await _groupRepository.GetByIdAsync(weddingId, groupId)
            ?? throw new NotFoundException("Guest group not found.");

        await ExecuteDbAsync(
            group.Id,
            weddingId,
            "DeleteGuestGroup",
            "Deleting guest group.",
            () => _groupRepository.DeleteAsync(group));
    }

    public async Task<GuestGroupResponseDto> RotateConfirmCodeAsync(Guid weddingId, Guid groupId)
    {
        var group = await _groupRepository.GetByIdAsync(weddingId, groupId)
            ?? throw new NotFoundException("Guest group not found.");

        group.ConfirmCode = await GenerateUniqueConfirmCodeAsync();

        await ExecuteDbAsync(
            group.Id,
            weddingId,
            "RotateGuestGroupConfirmCode",
            "Rotating guest group confirmation code.",
            () => _groupRepository.UpdateAsync(group));

        return MapGroup(group);
    }

    public async Task<GuestGroupResponseDto> SetInviteSentAsync(Guid weddingId, Guid groupId, SetInviteSentDto dto)
    {
        var group = await _groupRepository.GetByIdAsync(weddingId, groupId)
            ?? throw new NotFoundException("Guest group not found.");

        group.InviteSentAt = dto.IsSent ? DateTime.UtcNow : null;

        await ExecuteDbAsync(
            group.Id,
            weddingId,
            "SetGuestGroupInviteSent",
            "Updating guest group invite delivery state.",
            () => _groupRepository.UpdateAsync(group));

        return MapGroup(group);
    }

    public async Task<GuestGroupResponseDto> UpdateGuestStatusManuallyAsync(
        Guid weddingId,
        Guid groupId,
        Guid guestId,
        Guid actorUserId,
        UpdateGuestStatusDto dto)
    {
        if (!Enum.IsDefined(dto.Status))
        {
            throw new ValidationException("Invalid attendance status.");
        }

        var group = await _groupRepository.GetByIdAsync(weddingId, groupId)
            ?? throw new NotFoundException("Guest group not found.");

        var guest = group.Guests.FirstOrDefault(g => g.Id == guestId)
            ?? throw new NotFoundException("Guest not found.");

        guest.AttendanceStatus = dto.Status;
        if (dto.FullName is not null)
        {
            var trimmedName = dto.FullName.Trim();
            if (!guest.IsPlusOne && trimmedName.Length == 0)
            {
                throw new ValidationException("Guest full name cannot be empty.");
            }
            if (trimmedName.Length > 150)
            {
                throw new ValidationException("Guest full name must be 150 characters or fewer.");
            }
            guest.FullName = trimmedName;
        }

        if (dto.DietaryNotes is not null)
        {
            guest.DietaryNotes = TrimOptional(dto.DietaryNotes, 300);
        }

        if (dto.Status == AttendanceStatus.Pending)
        {
            guest.ResponseSource = null;
            guest.UpdatedByUserId = null;
            guest.UpdatedByUser = null;
            guest.RespondedAt = null;
        }
        else
        {
            var now = DateTime.UtcNow;
            guest.ResponseSource = ResponseSource.Manual;
            guest.UpdatedByUserId = actorUserId;
            guest.RespondedAt = now;
            group.LastRespondedAt = now;
        }

        await ExecuteDbAsync(
            guest.Id,
            weddingId,
            "UpdateGuestStatusManually",
            "Recording manual guest attendance update.",
            () => _groupRepository.UpdateAsync(group));

        // Reload to ensure UpdatedByUser navigation is populated if newly assigned.
        var refreshed = await _groupRepository.GetByIdAsync(weddingId, groupId) ?? group;
        return MapGroup(refreshed);
    }

    public async Task<AttendanceSettingsDto> GetSettingsAsync(Guid weddingId)
    {
        var wedding = await GetWeddingOrThrowAsync(weddingId);
        return MapSettings(wedding);
    }

    public async Task<AttendanceSettingsDto> UpdateSettingsAsync(Guid weddingId, UpdateAttendanceSettingsDto dto)
    {
        var wedding = await GetWeddingOrThrowAsync(weddingId);

        var phoneCountryCode = TrimOptional(dto.DefaultPhoneCountryCode, 8);
        if (phoneCountryCode is not null && !PhoneCountryCodeRegex().IsMatch(phoneCountryCode))
        {
            throw new ValidationException("Default phone country code must contain only digits (with optional leading +).");
        }

        var inviteTemplate = string.IsNullOrWhiteSpace(dto.InviteMessageTemplate)
            ? null
            : dto.InviteMessageTemplate.Trim();
        var reminderTemplate = string.IsNullOrWhiteSpace(dto.ReminderMessageTemplate)
            ? null
            : dto.ReminderMessageTemplate.Trim();

        if (inviteTemplate is { Length: > 2000 })
        {
            throw new ValidationException("Invite message template must be 2000 characters or fewer.");
        }

        if (reminderTemplate is { Length: > 2000 })
        {
            throw new ValidationException("Reminder message template must be 2000 characters or fewer.");
        }

        wedding.ConfirmEnabled = dto.ConfirmEnabled;
        wedding.ConfirmDeadline = dto.ConfirmDeadline;
        wedding.ConfirmMessage = TrimOptional(dto.ConfirmMessage, 500);
        wedding.AllowEditsBeforeDeadline = dto.AllowEditsBeforeDeadline;
        wedding.DefaultPhoneCountryCode = phoneCountryCode is null ? null : phoneCountryCode.TrimStart('+');
        wedding.InviteMessageTemplate = inviteTemplate;
        wedding.ReminderMessageTemplate = reminderTemplate;

        await ExecuteDbAsync(
            wedding.Id,
            weddingId,
            "UpdateAttendanceSettings",
            "Updating wedding attendance settings and message templates.",
            () => _weddingRepository.UpdateAsync(wedding));

        return MapSettings(wedding);
    }

    public async Task<GuestCustomFieldDto> CreateCustomFieldAsync(Guid weddingId, CreateGuestCustomFieldDto dto)
    {
        _ = await GetWeddingOrThrowAsync(weddingId);
        var label = ValidateCustomFieldLabel(dto.Label);
        var key = GuestMessageTemplateDefaults.SlugifyKey(label);

        if (string.IsNullOrEmpty(key))
        {
            throw new ValidationException("Custom detail label must contain letters or numbers.");
        }

        if (GuestMessageTemplateDefaults.BuiltInKeys.Contains(key))
        {
            throw new ConflictException(
                "That name conflicts with a built-in smart detail.",
                errorCode: "custom_field_key_conflict",
                title: "Custom detail conflict");
        }

        if (await _customFieldRepository.KeyExistsAsync(weddingId, key))
        {
            throw new ConflictException(
                "A custom detail with that name already exists.",
                errorCode: "custom_field_key_conflict",
                title: "Custom detail conflict");
        }

        var existingFields = await _customFieldRepository.GetAllByWeddingIdAsync(weddingId);
        var nextOrder = existingFields.Count == 0 ? 0 : existingFields.Max(f => f.DisplayOrder) + 1;

        var field = new GuestCustomField
        {
            Id = Guid.NewGuid(),
            WeddingId = weddingId,
            Key = key,
            Label = label,
            DefaultValue = TrimOptional(dto.DefaultValue, 200),
            DisplayOrder = nextOrder,
            CreatedAt = DateTime.UtcNow
        };

        await ExecuteDbAsync(
            field.Id,
            weddingId,
            "CreateGuestCustomField",
            "Creating custom guest detail definition.",
            () => _customFieldRepository.AddAsync(field));

        return MapCustomField(field);
    }

    public async Task<GuestCustomFieldDto> UpdateCustomFieldAsync(
        Guid weddingId,
        Guid fieldId,
        UpdateGuestCustomFieldDto dto)
    {
        var field = await _customFieldRepository.GetByIdAsync(weddingId, fieldId)
            ?? throw new NotFoundException("Custom detail not found.");

        field.Label = ValidateCustomFieldLabel(dto.Label);
        field.DefaultValue = TrimOptional(dto.DefaultValue, 200);

        await ExecuteDbAsync(
            field.Id,
            weddingId,
            "UpdateGuestCustomField",
            "Updating custom guest detail label/default value.",
            () => _customFieldRepository.UpdateAsync(field));

        return MapCustomField(field);
    }

    public async Task DeleteCustomFieldAsync(Guid weddingId, Guid fieldId)
    {
        var wedding = await GetWeddingOrThrowAsync(weddingId);
        var field = await _customFieldRepository.GetByIdAsync(weddingId, fieldId)
            ?? throw new NotFoundException("Custom detail not found.");

        var keyToRemove = field.Key;
        var groups = await _groupRepository.GetAllByWeddingIdAsync(weddingId);

        await ExecuteDbAsync(
            field.Id,
            weddingId,
            "DeleteGuestCustomField",
            "Deleting custom detail and cleaning templates/groups.",
            async () =>
            {
                await _customFieldRepository.DeleteAsync(field);

                var scrubbedInvite = GuestMessageTemplateDefaults.ScrubCustomToken(wedding.InviteMessageTemplate, keyToRemove);
                var scrubbedReminder = GuestMessageTemplateDefaults.ScrubCustomToken(wedding.ReminderMessageTemplate, keyToRemove);
                if (!string.Equals(scrubbedInvite, wedding.InviteMessageTemplate, StringComparison.Ordinal) ||
                    !string.Equals(scrubbedReminder, wedding.ReminderMessageTemplate, StringComparison.Ordinal))
                {
                    wedding.InviteMessageTemplate = string.IsNullOrWhiteSpace(scrubbedInvite) ? null : scrubbedInvite;
                    wedding.ReminderMessageTemplate = string.IsNullOrWhiteSpace(scrubbedReminder) ? null : scrubbedReminder;
                    await _weddingRepository.UpdateAsync(wedding);
                }

                foreach (var group in groups)
                {
                    if (group.CustomValues is not null && group.CustomValues.Remove(keyToRemove))
                    {
                        group.CustomValues = new Dictionary<string, string>(group.CustomValues);
                        await _groupRepository.UpdateAsync(group);
                    }
                }
            });
    }

    public async Task<PublicConfirmResponseDto> GetPublicConfirmAsync(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new NotFoundException(
                "This confirmation link could not be found.",
                errorCode: "confirm_link_not_found",
                title: "Confirmation link not found");
        }

        var group = await _groupRepository.GetByConfirmCodeAsync(code.Trim())
            ?? throw new NotFoundException(
                "This confirmation link could not be found.",
                errorCode: "confirm_link_not_found",
                title: "Confirmation link not found");

        var wedding = group.Wedding
            ?? throw new NotFoundException(
                "This confirmation link could not be found.",
                errorCode: "confirm_link_not_found",
                title: "Confirmation link not found");

        return MapPublicConfirm(wedding, group);
    }

    public async Task<PublicConfirmResponseDto> SubmitPublicConfirmAsync(string code, SubmitPublicConfirmDto dto)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new NotFoundException(
                "This confirmation link could not be found.",
                errorCode: "confirm_link_not_found",
                title: "Confirmation link not found");
        }

        var group = await _groupRepository.GetByConfirmCodeAsync(code.Trim())
            ?? throw new NotFoundException(
                "This confirmation link could not be found.",
                errorCode: "confirm_link_not_found",
                title: "Confirmation link not found");

        var wedding = group.Wedding
            ?? throw new NotFoundException(
                "This confirmation link could not be found.",
                errorCode: "confirm_link_not_found",
                title: "Confirmation link not found");

        var (canEdit, closedReason) = EvaluateEditability(wedding, group);
        if (!canEdit)
        {
            throw closedReason switch
            {
                "disabled" => new ConflictException(
                    "Attendance confirmations are currently closed.",
                    errorCode: "confirmations_closed",
                    title: "Confirmations closed"),
                "deadline_passed" => new ConflictException(
                    "The deadline to confirm attendance has passed.",
                    errorCode: "confirm_deadline_passed",
                    title: "Deadline passed"),
                _ => new ConflictException(
                    "Responses can no longer be edited after submission.",
                    errorCode: "confirm_edits_disabled",
                    title: "Edits disabled")
            };
        }

        if (dto.Guests is null || dto.Guests.Count == 0)
        {
            throw new ValidationException("Please include at least one guest in your response.");
        }

        var guestsById = group.Guests.ToDictionary(g => g.Id);
        var now = DateTime.UtcNow;

        foreach (var submitted in dto.Guests)
        {
            if (!Enum.IsDefined(submitted.AttendanceStatus))
            {
                throw new ValidationException("Invalid attendance status.");
            }

            if (!guestsById.TryGetValue(submitted.Id, out var guest))
            {
                throw new ValidationException("Submitted guest does not belong to this invitation.");
            }

            var previousStatus = guest.AttendanceStatus;
            var previousName = guest.FullName;
            var previousDietary = guest.DietaryNotes;

            guest.AttendanceStatus = submitted.AttendanceStatus;

            if (guest.IsPlusOne && submitted.FullName is not null)
            {
                guest.FullName = TrimOptional(submitted.FullName, 150) ?? string.Empty;
            }

            if (submitted.DietaryNotes is not null)
            {
                guest.DietaryNotes = TrimOptional(submitted.DietaryNotes, 300);
            }

            var changed =
                previousStatus != guest.AttendanceStatus ||
                !string.Equals(previousName, guest.FullName, StringComparison.Ordinal) ||
                !string.Equals(previousDietary, guest.DietaryNotes, StringComparison.Ordinal);

            if (guest.AttendanceStatus == AttendanceStatus.Pending)
            {
                if (changed)
                {
                    guest.ResponseSource = null;
                    guest.UpdatedByUserId = null;
                    guest.UpdatedByUser = null;
                    guest.RespondedAt = null;
                }
            }
            else if (changed || guest.RespondedAt is null)
            {
                guest.ResponseSource = ResponseSource.GuestLink;
                guest.UpdatedByUserId = null;
                guest.UpdatedByUser = null;
                guest.RespondedAt = now;
            }
        }

        if (dto.GuestNote is not null)
        {
            group.GuestNote = TrimOptional(dto.GuestNote, 1000);
        }

        group.LastRespondedAt = now;

        await ExecuteDbAsync(
            group.Id,
            wedding.Id,
            "SubmitPublicConfirm",
            "Saving guest attendance response from personal link.",
            () => _groupRepository.UpdateAsync(group));

        return MapPublicConfirm(wedding, group);
    }

    private async Task<Wedding> GetWeddingOrThrowAsync(Guid weddingId)
    {
        return await _weddingRepository.GetByIdAsync(weddingId)
            ?? throw new NotFoundException("Wedding not found.");
    }

    private async Task<string> GenerateUniqueConfirmCodeAsync()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var candidate = TokenSecurityHelper.GenerateUrlSafeToken(16);
            if (!await _groupRepository.ConfirmCodeExistsAsync(candidate))
            {
                return candidate;
            }
        }

        return TokenSecurityHelper.GenerateUrlSafeToken(24);
    }

    private static (bool CanEdit, string? ClosedReason) EvaluateEditability(Wedding wedding, GuestGroup group)
    {
        if (!wedding.ConfirmEnabled)
        {
            return (false, "disabled");
        }

        if (wedding.ConfirmDeadline.HasValue &&
            DateOnly.FromDateTime(DateTime.UtcNow) > wedding.ConfirmDeadline.Value)
        {
            return (false, "deadline_passed");
        }

        if (!wedding.AllowEditsBeforeDeadline && group.LastRespondedAt.HasValue)
        {
            return (false, "already_submitted");
        }

        return (true, null);
    }

    internal static GuestAttendanceSummaryDto BuildSummary(List<GuestGroup> groups)
    {
        var allGuests = groups.SelectMany(g => g.Guests).ToList();
        return new GuestAttendanceSummaryDto
        {
            TotalGroups = groups.Count,
            SentGroups = groups.Count(g => g.InviteSentAt.HasValue),
            InvitedCount = allGuests.Count,
            ConfirmedCount = allGuests.Count(g => g.AttendanceStatus == AttendanceStatus.Confirmed),
            PendingCount = allGuests.Count(g => g.AttendanceStatus == AttendanceStatus.Pending),
            DeclinedCount = allGuests.Count(g => g.AttendanceStatus == AttendanceStatus.Declined),
            ConfirmedAdults = allGuests.Count(g => g.AttendanceStatus == AttendanceStatus.Confirmed && g.AgeGroup == AgeGroup.Adult),
            ConfirmedChildren = allGuests.Count(g => g.AttendanceStatus == AttendanceStatus.Confirmed && g.AgeGroup == AgeGroup.Child),
            ConfirmedInfants = allGuests.Count(g => g.AttendanceStatus == AttendanceStatus.Confirmed && g.AgeGroup == AgeGroup.Infant),
            DietaryNotesCount = allGuests.Count(g => !string.IsNullOrWhiteSpace(g.DietaryNotes))
        };
    }

    private static GuestGroupResponseDto MapGroup(GuestGroup group) => new()
    {
        Id = group.Id,
        WeddingId = group.WeddingId,
        Name = group.Name,
        ContactName = group.ContactName,
        Phone = group.Phone,
        Email = group.Email,
        Side = group.Side,
        ConfirmCode = group.ConfirmCode,
        InviteSentAt = group.InviteSentAt,
        LastRespondedAt = group.LastRespondedAt,
        GuestNote = group.GuestNote,
        CustomValues = group.CustomValues is null
            ? new Dictionary<string, string>()
            : new Dictionary<string, string>(group.CustomValues),
        CreatedAt = group.CreatedAt,
        Guests = (group.Guests ?? [])
            .OrderBy(g => g.DisplayOrder)
            .Select(g => new GuestResponseDto
            {
                Id = g.Id,
                FullName = g.FullName,
                AgeGroup = g.AgeGroup,
                AttendanceStatus = g.AttendanceStatus,
                ResponseSource = g.ResponseSource,
                UpdatedByUserId = g.UpdatedByUserId,
                UpdatedByUserName = g.UpdatedByUser?.Name,
                DietaryNotes = g.DietaryNotes,
                IsPlusOne = g.IsPlusOne,
                DisplayOrder = g.DisplayOrder,
                RespondedAt = g.RespondedAt
            })
            .ToList()
    };

    private static GuestCustomFieldDto MapCustomField(GuestCustomField field) => new()
    {
        Id = field.Id,
        Key = field.Key,
        Label = field.Label,
        DefaultValue = field.DefaultValue,
        DisplayOrder = field.DisplayOrder
    };

    private static AttendanceSettingsDto MapSettings(Wedding wedding)
    {
        var language = SupportedLanguages.NormalizeOrDefault(wedding.DefaultLanguage);
        return new AttendanceSettingsDto
        {
            ConfirmEnabled = wedding.ConfirmEnabled,
            ConfirmDeadline = wedding.ConfirmDeadline,
            ConfirmMessage = wedding.ConfirmMessage,
            AllowEditsBeforeDeadline = wedding.AllowEditsBeforeDeadline,
            DefaultPhoneCountryCode = wedding.DefaultPhoneCountryCode,
            EffectivePhoneCountryCode = GuestMessageTemplateDefaults.ResolveDefaultPhoneCountryCode(
                wedding.DefaultPhoneCountryCode,
                language),
            DefaultLanguage = language,
            InviteMessageTemplate = wedding.InviteMessageTemplate,
            ReminderMessageTemplate = wedding.ReminderMessageTemplate,
            EffectiveInviteTemplate = string.IsNullOrWhiteSpace(wedding.InviteMessageTemplate)
                ? GuestMessageTemplateDefaults.GetDefaultInviteTemplate(language)
                : wedding.InviteMessageTemplate,
            EffectiveReminderTemplate = string.IsNullOrWhiteSpace(wedding.ReminderMessageTemplate)
                ? GuestMessageTemplateDefaults.GetDefaultReminderTemplate(language)
                : wedding.ReminderMessageTemplate
        };
    }

    private static PublicConfirmResponseDto MapPublicConfirm(Wedding wedding, GuestGroup group)
    {
        var (canEdit, closedReason) = EvaluateEditability(wedding, group);
        return new PublicConfirmResponseDto
        {
            WeddingName = wedding.Name,
            WeddingDate = wedding.WeddingDate,
            Location = wedding.Location,
            DefaultLanguage = SupportedLanguages.NormalizeOrDefault(wedding.DefaultLanguage),
            ConfirmEnabled = wedding.ConfirmEnabled,
            ConfirmDeadline = wedding.ConfirmDeadline,
            ConfirmMessage = wedding.ConfirmMessage,
            AllowEditsBeforeDeadline = wedding.AllowEditsBeforeDeadline,
            CanEdit = canEdit,
            ClosedReason = closedReason,
            GroupName = group.Name,
            ContactName = group.ContactName,
            GuestNote = group.GuestNote,
            LastRespondedAt = group.LastRespondedAt,
            Guests = (group.Guests ?? [])
                .OrderBy(g => g.DisplayOrder)
                .Select(g => new PublicConfirmGuestDto
                {
                    Id = g.Id,
                    FullName = g.FullName,
                    AgeGroup = g.AgeGroup,
                    AttendanceStatus = g.AttendanceStatus,
                    IsPlusOne = g.IsPlusOne,
                    DietaryNotes = g.DietaryNotes
                })
                .ToList()
        };
    }

    internal static string ValidateGroupName(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new ValidationException("Group name is required.");
        }
        if (trimmed.Length > 150)
        {
            throw new ValidationException("Group name must be 150 characters or fewer.");
        }
        return trimmed;
    }

    private static string ValidateCustomFieldLabel(string? label)
    {
        var trimmed = label?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new ValidationException("Custom detail name is required.");
        }
        if (trimmed.Length > 60)
        {
            throw new ValidationException("Custom detail name must be 60 characters or fewer.");
        }
        return trimmed;
    }

    internal static void ValidateGuestInputs(List<GuestInputDto>? guests)
    {
        if (guests is null || guests.Count == 0)
        {
            throw new ValidationException("A group must contain at least one guest.");
        }

        foreach (var guest in guests)
        {
            if (!Enum.IsDefined(guest.AgeGroup))
            {
                throw new ValidationException("Invalid guest age group.");
            }

            var name = guest.FullName?.Trim() ?? string.Empty;
            if (!guest.IsPlusOne && name.Length == 0)
            {
                throw new ValidationException("Each named guest must have a full name.");
            }

            if (name.Length > 150)
            {
                throw new ValidationException("Guest full name must be 150 characters or fewer.");
            }
        }
    }

    internal static Dictionary<string, string> SanitizeCustomValues(Dictionary<string, string>? values)
    {
        var sanitized = new Dictionary<string, string>(StringComparer.Ordinal);
        if (values is null)
        {
            return sanitized;
        }

        foreach (var (rawKey, rawValue) in values)
        {
            var key = rawKey?.Trim();
            var value = rawValue?.Trim();
            if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(value))
            {
                sanitized[key] = value.Length > 200 ? value[..200] : value;
            }
        }

        return sanitized;
    }

    internal static string? TrimOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new ValidationException($"Value must be {maxLength} characters or fewer.");
        }

        return trimmed;
    }

    private async Task ExecuteDbAsync(
        Guid entityId,
        Guid weddingId,
        string operation,
        string message,
        Func<Task> action)
    {
        _diagnostics.Record(
            "DatabaseSaveStarted",
            message,
            new { entityId, weddingId, operation, transactionStatus = "Pending" });

        try
        {
            await action();
            _diagnostics.Record(
                "DatabaseSaveCompleted",
                $"{operation} committed.",
                new { entityId, weddingId, operation, transactionStatus = "Committed" });
        }
        catch (Exception ex)
        {
            _diagnostics.Record(
                "DatabaseSaveFailed",
                $"{operation} failed.",
                new { entityId, weddingId, operation, transactionStatus = "RolledBack", exceptionType = ex.GetType().Name });
            throw;
        }
    }

    [GeneratedRegex(@"^\+?\d{1,4}$")]
    private static partial Regex PhoneCountryCodeRegex();
}
