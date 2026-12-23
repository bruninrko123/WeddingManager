using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.DTOs;

public class GuestInputDto
{
    public Guid? Id { get; set; }
    public string FullName { get; set; } = "";
    public AgeGroup AgeGroup { get; set; } = AgeGroup.Adult;
    public bool IsPlusOne { get; set; }
    public string? DietaryNotes { get; set; }
}

public class GuestResponseDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = "";
    public AgeGroup AgeGroup { get; set; }
    public AttendanceStatus AttendanceStatus { get; set; }
    public ResponseSource? ResponseSource { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public string? UpdatedByUserName { get; set; }
    public string? DietaryNotes { get; set; }
    public bool IsPlusOne { get; set; }
    public int DisplayOrder { get; set; }
    public DateTime? RespondedAt { get; set; }
}

public class CreateGuestGroupDto
{
    public string Name { get; set; } = "";
    public string? ContactName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Side { get; set; }
    public Dictionary<string, string>? CustomValues { get; set; }
    public List<GuestInputDto> Guests { get; set; } = new();
}

public class UpdateGuestGroupDto
{
    public string Name { get; set; } = "";
    public string? ContactName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Side { get; set; }
    public Dictionary<string, string>? CustomValues { get; set; }
    public List<GuestInputDto> Guests { get; set; } = new();
}

public class GuestGroupResponseDto
{
    public Guid Id { get; set; }
    public Guid WeddingId { get; set; }
    public string Name { get; set; } = "";
    public string? ContactName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Side { get; set; }
    public string ConfirmCode { get; set; } = "";
    public DateTime? InviteSentAt { get; set; }
    public DateTime? LastRespondedAt { get; set; }
    public string? GuestNote { get; set; }
    public Dictionary<string, string> CustomValues { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public List<GuestResponseDto> Guests { get; set; } = new();
}

public class SetInviteSentDto
{
    public bool IsSent { get; set; }
}

public class UpdateGuestStatusDto
{
    public AttendanceStatus Status { get; set; }
    public string? FullName { get; set; }
    public string? DietaryNotes { get; set; }
}

public class GuestCustomFieldDto
{
    public Guid Id { get; set; }
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    public string? DefaultValue { get; set; }
    public int DisplayOrder { get; set; }
}

public class CreateGuestCustomFieldDto
{
    public string Label { get; set; } = "";
    public string? DefaultValue { get; set; }
}

public class UpdateGuestCustomFieldDto
{
    public string Label { get; set; } = "";
    public string? DefaultValue { get; set; }
}

public class AttendanceSettingsDto
{
    public bool ConfirmEnabled { get; set; }
    public DateOnly? ConfirmDeadline { get; set; }
    public string? ConfirmMessage { get; set; }
    public bool AllowEditsBeforeDeadline { get; set; }
    public string? DefaultPhoneCountryCode { get; set; }
    public string EffectivePhoneCountryCode { get; set; } = "1";
    public string DefaultLanguage { get; set; } = "en";
    public string? InviteMessageTemplate { get; set; }
    public string? ReminderMessageTemplate { get; set; }
    public string EffectiveInviteTemplate { get; set; } = "";
    public string EffectiveReminderTemplate { get; set; } = "";
}

public class UpdateAttendanceSettingsDto
{
    public bool ConfirmEnabled { get; set; } = true;
    public DateOnly? ConfirmDeadline { get; set; }
    public string? ConfirmMessage { get; set; }
    public bool AllowEditsBeforeDeadline { get; set; } = true;
    public string? DefaultPhoneCountryCode { get; set; }
    public string? InviteMessageTemplate { get; set; }
    public string? ReminderMessageTemplate { get; set; }
}

public class GuestAttendanceSummaryDto
{
    public int TotalGroups { get; set; }
    public int SentGroups { get; set; }
    public int InvitedCount { get; set; }
    public int ConfirmedCount { get; set; }
    public int PendingCount { get; set; }
    public int DeclinedCount { get; set; }
    public int ConfirmedAdults { get; set; }
    public int ConfirmedChildren { get; set; }
    public int ConfirmedInfants { get; set; }
    public int DietaryNotesCount { get; set; }
}

public class GuestWorkspaceDto
{
    public GuestAttendanceSummaryDto Summary { get; set; } = new();
    public List<GuestGroupResponseDto> Groups { get; set; } = new();
    public List<GuestCustomFieldDto> CustomFields { get; set; } = new();
    public AttendanceSettingsDto Settings { get; set; } = new();
}

public class PublicConfirmGuestDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = "";
    public AgeGroup AgeGroup { get; set; }
    public AttendanceStatus AttendanceStatus { get; set; }
    public bool IsPlusOne { get; set; }
    public string? DietaryNotes { get; set; }
}

public class PublicConfirmResponseDto
{
    public string WeddingName { get; set; } = "";
    public DateOnly WeddingDate { get; set; }
    public string Location { get; set; } = "";
    public string DefaultLanguage { get; set; } = "en";
    public bool ConfirmEnabled { get; set; }
    public DateOnly? ConfirmDeadline { get; set; }
    public string? ConfirmMessage { get; set; }
    public bool AllowEditsBeforeDeadline { get; set; }
    public bool CanEdit { get; set; }
    public string? ClosedReason { get; set; }
    public string GroupName { get; set; } = "";
    public string? ContactName { get; set; }
    public string? GuestNote { get; set; }
    public DateTime? LastRespondedAt { get; set; }
    public List<PublicConfirmGuestDto> Guests { get; set; } = new();
}

public class SubmitPublicConfirmGuestDto
{
    public Guid Id { get; set; }
    public AttendanceStatus AttendanceStatus { get; set; }
    public string? FullName { get; set; }
    public string? DietaryNotes { get; set; }
}

public class SubmitPublicConfirmDto
{
    public string? GuestNote { get; set; }
    public List<SubmitPublicConfirmGuestDto> Guests { get; set; } = new();
}
