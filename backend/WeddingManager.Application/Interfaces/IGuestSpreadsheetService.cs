using WeddingManager.Application.DTOs;
using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Abstraction for parsing, generating templates, and exporting guest spreadsheets (.xlsx and .csv)
/// so Domain and Application layers remain free of spreadsheet library dependencies.
/// </summary>
public interface IGuestSpreadsheetService
{
    ParsedSpreadsheetDto Parse(
        Stream fileStream,
        string fileName,
        long fileLength,
        IReadOnlyList<GuestCustomField> customFields);

    SpreadsheetFileResult GenerateTemplate(
        string format,
        string language,
        string weddingName,
        IReadOnlyList<GuestCustomField> customFields);

    SpreadsheetFileResult GenerateExport(
        string format,
        Wedding wedding,
        GuestAttendanceSummaryDto summary,
        IReadOnlyList<GuestGroup> groups,
        IReadOnlyList<GuestCustomField> customFields);
}
