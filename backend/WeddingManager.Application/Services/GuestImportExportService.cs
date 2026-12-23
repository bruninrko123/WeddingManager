using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.Security;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.Services;

/// <summary>
/// Orchestrates spreadsheet parsing, duplicate-aware atomic batch imports, template downloads,
/// and filtered guest exports without referencing spreadsheet libraries directly.
/// </summary>
public partial class GuestImportExportService
{
    private const int MaxGuestsPerCommit = 1500;

    private readonly IGuestGroupRepository _groupRepository;
    private readonly IGuestCustomFieldRepository _customFieldRepository;
    private readonly IWeddingRepository _weddingRepository;
    private readonly IGuestSpreadsheetService _spreadsheetService;
    private readonly IRequestDiagnostics _diagnostics;

    public GuestImportExportService(
        IGuestGroupRepository groupRepository,
        IGuestCustomFieldRepository customFieldRepository,
        IWeddingRepository weddingRepository,
        IGuestSpreadsheetService spreadsheetService,
        IRequestDiagnostics diagnostics)
    {
        _groupRepository = groupRepository;
        _customFieldRepository = customFieldRepository;
        _weddingRepository = weddingRepository;
        _spreadsheetService = spreadsheetService;
        _diagnostics = diagnostics;
    }

    public async Task<ParsedSpreadsheetDto> ParseImportFileAsync(
        Guid weddingId,
        Stream fileStream,
        string fileName,
        long fileLength)
    {
        _ = await GetWeddingOrThrowAsync(weddingId);
        var customFields = await _customFieldRepository.GetAllByWeddingIdAsync(weddingId);

        _diagnostics.Record(
            "GuestImportParseStarted",
            "Parsing uploaded guest spreadsheet.",
            new { weddingId, fileName, fileLength });

        var parsed = _spreadsheetService.Parse(fileStream, fileName, fileLength, customFields);

        _diagnostics.Record(
            "GuestImportParseCompleted",
            "Parsed uploaded guest spreadsheet.",
            new { weddingId, rowCount = parsed.TotalRowCount, headerCount = parsed.Headers.Count });

        return parsed;
    }

    public async Task<CommitGuestImportResultDto> CommitImportAsync(Guid weddingId, CommitGuestImportDto dto)
    {
        _ = await GetWeddingOrThrowAsync(weddingId);

        var policy = string.IsNullOrWhiteSpace(dto.DuplicatePolicy)
            ? "skip"
            : dto.DuplicatePolicy.Trim().ToLowerInvariant();
        if (policy is not "skip" and not "create")
        {
            throw new ValidationException("Duplicate policy must be 'skip' or 'create'.");
        }

        if (dto.Groups is null || dto.Groups.Count == 0)
        {
            throw new ValidationException("Please include at least one guest group to import.");
        }

        var totalGuestCount = dto.Groups.Sum(g => g.Guests?.Count ?? 0);
        if (totalGuestCount > MaxGuestsPerCommit)
        {
            throw new ValidationException(
                $"Imports are limited to {MaxGuestsPerCommit} guests per batch.",
                errorCode: "import_row_limit_exceeded",
                title: "Too many rows");
        }

        var existingGroups = await _groupRepository.GetAllByWeddingIdAsync(weddingId);
        var existingNames = new HashSet<string>(StringComparer.Ordinal);
        var existingPhones = new HashSet<string>(StringComparer.Ordinal);
        var existingCodes = new HashSet<string>(StringComparer.Ordinal);

        foreach (var existing in existingGroups)
        {
            var normName = NormalizeMatchText(existing.Name);
            if (normName.Length > 0)
            {
                existingNames.Add(normName);
            }

            var normPhone = NormalizePhoneDigits(existing.Phone);
            if (normPhone.Length >= 7)
            {
                existingPhones.Add(normPhone);
            }

            if (!string.IsNullOrEmpty(existing.ConfirmCode))
            {
                existingCodes.Add(existing.ConfirmCode);
            }
        }

        var toCreate = new List<GuestGroup>();
        var skippedGroupsCount = 0;
        var now = DateTime.UtcNow;

        foreach (var input in dto.Groups)
        {
            var name = GuestAttendanceService.ValidateGroupName(input.Name);
            GuestAttendanceService.ValidateGuestInputs(input.Guests);
            var contactName = GuestAttendanceService.TrimOptional(input.ContactName, 120);
            var phone = GuestAttendanceService.TrimOptional(input.Phone, 40);
            var email = GuestAttendanceService.TrimOptional(input.Email, 256);
            var side = GuestAttendanceService.TrimOptional(input.Side, 60);
            var customValues = GuestAttendanceService.SanitizeCustomValues(input.CustomValues);

            var normName = NormalizeMatchText(name);
            var normPhone = NormalizePhoneDigits(phone);
            var isDuplicate =
                (normName.Length > 0 && existingNames.Contains(normName)) ||
                (normPhone.Length >= 7 && existingPhones.Contains(normPhone));

            if (isDuplicate && policy == "skip")
            {
                skippedGroupsCount++;
                continue;
            }

            var confirmCode = await GenerateUniqueConfirmCodeAsync(existingCodes);
            existingCodes.Add(confirmCode);
            if (normName.Length > 0)
            {
                existingNames.Add(normName);
            }
            if (normPhone.Length >= 7)
            {
                existingPhones.Add(normPhone);
            }

            var groupId = Guid.NewGuid();
            var group = new GuestGroup
            {
                Id = groupId,
                WeddingId = weddingId,
                Name = name,
                ContactName = contactName,
                Phone = phone,
                Email = email,
                Side = side,
                ConfirmCode = confirmCode,
                CustomValues = customValues,
                CreatedAt = now,
                Guests = input.Guests.Select((guestInput, index) => new Guest
                {
                    Id = Guid.NewGuid(),
                    GuestGroupId = groupId,
                    FullName = guestInput.IsPlusOne
                        ? (guestInput.FullName?.Trim() ?? string.Empty)
                        : guestInput.FullName.Trim(),
                    AgeGroup = guestInput.AgeGroup,
                    AttendanceStatus = AttendanceStatus.Pending,
                    IsPlusOne = guestInput.IsPlusOne,
                    DietaryNotes = GuestAttendanceService.TrimOptional(guestInput.DietaryNotes, 300),
                    DisplayOrder = index
                }).ToList()
            };

            toCreate.Add(group);
        }

        if (toCreate.Count > 0)
        {
            _diagnostics.Record(
                "DatabaseSaveStarted",
                "Committing imported guest groups batch.",
                new
                {
                    weddingId,
                    operation = "CommitGuestImport",
                    groupsCount = toCreate.Count,
                    guestsCount = toCreate.Sum(g => g.Guests.Count),
                    skippedGroupsCount,
                    transactionStatus = "Pending"
                });

            try
            {
                await _groupRepository.AddRangeAsync(toCreate);
                _diagnostics.Record(
                    "DatabaseSaveCompleted",
                    "CommitGuestImport committed.",
                    new
                    {
                        weddingId,
                        operation = "CommitGuestImport",
                        groupsCount = toCreate.Count,
                        guestsCount = toCreate.Sum(g => g.Guests.Count),
                        skippedGroupsCount,
                        transactionStatus = "Committed"
                    });
            }
            catch (Exception ex)
            {
                _diagnostics.Record(
                    "DatabaseSaveFailed",
                    "CommitGuestImport failed.",
                    new
                    {
                        weddingId,
                        operation = "CommitGuestImport",
                        transactionStatus = "RolledBack",
                        exceptionType = ex.GetType().Name
                    });
                throw;
            }
        }

        var refreshedGroups = await _groupRepository.GetAllByWeddingIdAsync(weddingId);

        return new CommitGuestImportResultDto
        {
            CreatedGroupsCount = toCreate.Count,
            CreatedGuestsCount = toCreate.Sum(g => g.Guests.Count),
            SkippedGroupsCount = skippedGroupsCount,
            Summary = GuestAttendanceService.BuildSummary(refreshedGroups)
        };
    }

    public async Task<SpreadsheetFileResult> GenerateTemplateAsync(Guid weddingId, string? format)
    {
        var wedding = await GetWeddingOrThrowAsync(weddingId);
        var customFields = await _customFieldRepository.GetAllByWeddingIdAsync(weddingId);
        return _spreadsheetService.GenerateTemplate(format ?? "xlsx", wedding.DefaultLanguage, wedding.Name, customFields);
    }

    public async Task<SpreadsheetFileResult> ExportGuestsAsync(
        Guid weddingId,
        string? format,
        GuestExportFilterDto filter)
    {
        var wedding = await GetWeddingOrThrowAsync(weddingId);
        var groups = await _groupRepository.GetAllByWeddingIdAsync(weddingId);
        var customFields = await _customFieldRepository.GetAllByWeddingIdAsync(weddingId);

        var filtered = ApplyExportFilters(groups, filter);
        var summary = GuestAttendanceService.BuildSummary(filtered);

        return _spreadsheetService.GenerateExport(format ?? "xlsx", wedding, summary, filtered, customFields);
    }

    private static List<GuestGroup> ApplyExportFilters(List<GuestGroup> groups, GuestExportFilterDto filter)
    {
        var status = filter.Status?.Trim().ToLowerInvariant();
        var delivery = filter.Delivery?.Trim().ToLowerInvariant();
        var side = filter.Side?.Trim();

        return groups.Where(group =>
        {
            if (delivery == "sent" && !group.InviteSentAt.HasValue)
            {
                return false;
            }
            if (delivery == "not_sent" && group.InviteSentAt.HasValue)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(side) && !string.Equals(side, "all", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.Equals(group.Side?.Trim(), side, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            if (filter.DietaryOnly && !group.Guests.Any(g => !string.IsNullOrWhiteSpace(g.DietaryNotes)))
            {
                return false;
            }

            if (status == "confirmed" && !group.Guests.Any(g => g.AttendanceStatus == AttendanceStatus.Confirmed))
            {
                return false;
            }
            if (status == "pending" && !group.Guests.Any(g => g.AttendanceStatus == AttendanceStatus.Pending))
            {
                return false;
            }
            if (status == "declined" && !(group.Guests.Count > 0 && group.Guests.All(g => g.AttendanceStatus == AttendanceStatus.Declined)))
            {
                return false;
            }

            return true;
        }).ToList();
    }

    private async Task<Wedding> GetWeddingOrThrowAsync(Guid weddingId) =>
        await _weddingRepository.GetByIdAsync(weddingId)
        ?? throw new NotFoundException("Wedding not found.");

    private async Task<string> GenerateUniqueConfirmCodeAsync(HashSet<string> reservedCodes)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var candidate = TokenSecurityHelper.GenerateUrlSafeToken(16);
            if (!reservedCodes.Contains(candidate) && !await _groupRepository.ConfirmCodeExistsAsync(candidate))
            {
                return candidate;
            }
        }

        return TokenSecurityHelper.GenerateUrlSafeToken(24);
    }

    private static string NormalizeMatchText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch);
            }
        }

        var lower = sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
        return WhitespaceRegex().Replace(lower, " ").Trim();
    }

    private static string NormalizePhoneDigits(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : NonDigitRegex().Replace(value, string.Empty);

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"[^\d]")]
    private static partial Regex NonDigitRegex();
}
