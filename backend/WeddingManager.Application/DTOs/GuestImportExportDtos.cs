namespace WeddingManager.Application.DTOs;

public class ParsedSpreadsheetDto
{
    public List<string> Headers { get; set; } = new();
    public Dictionary<string, string?> SuggestedMapping { get; set; } = new();
    public List<Dictionary<string, string>> RawRows { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public int TotalRowCount { get; set; }
}

public class ImportGuestGroupInputDto
{
    public string Name { get; set; } = "";
    public string? ContactName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Side { get; set; }
    public Dictionary<string, string>? CustomValues { get; set; }
    public List<GuestInputDto> Guests { get; set; } = new();
}

public class CommitGuestImportDto
{
    public string DuplicatePolicy { get; set; } = "skip";
    public List<ImportGuestGroupInputDto> Groups { get; set; } = new();
}

public class CommitGuestImportResultDto
{
    public int CreatedGroupsCount { get; set; }
    public int CreatedGuestsCount { get; set; }
    public int SkippedGroupsCount { get; set; }
    public GuestAttendanceSummaryDto Summary { get; set; } = new();
}

public class SpreadsheetFileResult
{
    public byte[] Content { get; set; } = [];
    public string ContentType { get; set; } = "";
    public string FileName { get; set; } = "";
}

public class GuestExportFilterDto
{
    public string? Status { get; set; }
    public string? Side { get; set; }
    public string? Delivery { get; set; }
    public bool DietaryOnly { get; set; }
}
