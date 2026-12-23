using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Constants;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Infraestructure.Spreadsheets;

/// <summary>
/// ClosedXML-backed adapter for parsing, template generation, and export of wedding guest spreadsheets.
/// Keeps ClosedXML strictly inside the Infrastructure layer.
/// </summary>
public sealed partial class ClosedXmlGuestSpreadsheetService : IGuestSpreadsheetService
{
    private const long MaxFileSizeBytes = 5L * 1024 * 1024;
    private const int MaxDataRows = 1500;
    private const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string CsvContentType = "text/csv; charset=utf-8";

    private static readonly string[] CanonicalKeys =
    [
        "group",
        "guest_name",
        "contact_name",
        "phone",
        "email",
        "side",
        "age_group",
        "dietary_notes",
        "is_plus_one"
    ];

    private static readonly Dictionary<string, string[]> HeaderSynonyms = new(StringComparer.Ordinal)
    {
        ["group"] =
        [
            "group", "group name", "household", "party", "family", "family name",
            "grupo", "nome do grupo", "familia", "nome da familia", "convite", "casa",
            "nombre del grupo", "nombre de la familia", "invitacion", "hogar"
        ],
        ["guest_name"] =
        [
            "guest name", "guest", "full name", "name", "person", "attendee",
            "nome do convidado", "convidado", "convidada", "nome completo", "nome", "pessoa",
            "nombre del invitado", "invitado", "invitada", "nombre completo", "nombre", "persona"
        ],
        ["contact_name"] =
        [
            "contact name", "contact", "primary contact", "recipient",
            "nome do contato", "contato", "responsavel", "destinatario",
            "nombre del contacto", "contacto", "responsable", "destinatario"
        ],
        ["phone"] =
        [
            "phone", "whatsapp", "whatsapp phone", "mobile", "cell", "cellphone", "tel", "telephone", "number",
            "telefone", "celular", "fone", "numero", "whatsapp telefone", "telefone whatsapp",
            "telefono", "movil", "telefono whatsapp", "whatsapp telefono", "numero"
        ],
        ["email"] =
        [
            "email", "e mail", "email address", "mail",
            "endereco de email", "correo", "correo electronico"
        ],
        ["side"] =
        [
            "side", "side tag", "tag", "category", "relationship", "circle",
            "lado", "etiqueta", "lado tag", "categoria", "relacao", "grupo tag", "origem",
            "lado etiqueta", "relacion", "origen"
        ],
        ["age_group"] =
        [
            "age group", "age", "type", "adult child", "age category",
            "faixa etaria", "idade", "tipo", "adulto crianca", "classificacao",
            "grupo de edad", "rango de edad", "edad", "adulto nino", "clasificacion"
        ],
        ["dietary_notes"] =
        [
            "dietary notes", "dietary", "diet", "allergies", "allergy", "food restrictions", "dietary restrictions",
            "restricoes alimentares", "restricao alimentar", "restricoes", "restricao", "alergias", "alergia",
            "dieta", "observacoes alimentares", "notas alimentares",
            "notas alimentarias", "restricciones alimentarias", "restriccion alimentaria", "alergias", "alergia"
        ],
        ["is_plus_one"] =
        [
            "is plus one", "plus one", "plus 1", "1", "companion",
            "acompanhante", "e acompanhante", "mais um",
            "acompanante", "es acompanante", "mas uno"
        ]
    };

    public ParsedSpreadsheetDto Parse(
        Stream fileStream,
        string fileName,
        long fileLength,
        IReadOnlyList<GuestCustomField> customFields)
    {
        if (fileLength <= 0)
        {
            throw new ValidationException(
                "The uploaded file is empty.",
                errorCode: "import_file_empty",
                title: "Empty file");
        }

        if (fileLength > MaxFileSizeBytes)
        {
            throw new ValidationException(
                "The uploaded file exceeds the 5 MB limit.",
                errorCode: "import_file_too_large",
                title: "File too large");
        }

        var extension = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        if (extension is not ".xlsx" and not ".csv")
        {
            throw new ValidationException(
                "Only .xlsx and .csv files are supported.",
                errorCode: "import_unsupported_format",
                title: "Unsupported file format");
        }

        var buffer = ReadBoundedBytes(fileStream);
        if (buffer.Length == 0)
        {
            throw new ValidationException(
                "The uploaded file is empty.",
                errorCode: "import_file_empty",
                title: "Empty file");
        }

        var (headers, rawRows, warnings) = extension == ".csv"
            ? ParseCsv(buffer)
            : ParseXlsx(buffer);

        if (headers.Count == 0 || rawRows.Count == 0)
        {
            throw new ValidationException(
                "No guest rows were found in the uploaded file.",
                errorCode: "import_no_rows",
                title: "No rows found");
        }

        var suggestedMapping = BuildSuggestedMapping(headers, customFields);

        return new ParsedSpreadsheetDto
        {
            Headers = headers,
            SuggestedMapping = suggestedMapping,
            RawRows = rawRows,
            Warnings = warnings,
            TotalRowCount = rawRows.Count
        };
    }

    public SpreadsheetFileResult GenerateTemplate(
        string format,
        string language,
        string weddingName,
        IReadOnlyList<GuestCustomField> customFields)
    {
        var normalizedFormat = NormalizeFormat(format);
        var lang = SupportedLanguages.NormalizeOrDefault(language);
        var orderedCustom = customFields.OrderBy(f => f.DisplayOrder).ToList();
        var labels = GetLocalizedLabels(lang);

        var headers = new List<string>
        {
            labels.ColGroup,
            labels.ColGuestName,
            labels.ColAgeGroup,
            labels.ColPlusOne,
            labels.ColContactName,
            labels.ColPhone,
            labels.ColEmail,
            labels.ColSide,
            labels.ColDietaryNotes
        };
        headers.AddRange(orderedCustom.Select(f => f.Label));

        var sampleRows = BuildTemplateSampleRows(labels, orderedCustom);
        var safeBase = SlugifyFileName(weddingName, "guests-template");

        if (normalizedFormat == "csv")
        {
            var csvBytes = BuildCsvBytes(headers, sampleRows);
            return new SpreadsheetFileResult
            {
                Content = csvBytes,
                ContentType = CsvContentType,
                FileName = $"{safeBase}-template.csv"
            };
        }

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add(labels.SheetGuests);

        for (var col = 0; col < headers.Count; col++)
        {
            var cell = ws.Cell(1, col + 1);
            SetSafeTextCell(cell, headers[col]);
            StyleHeaderCell(cell);
        }

        for (var rowIdx = 0; rowIdx < sampleRows.Count; rowIdx++)
        {
            var row = sampleRows[rowIdx];
            for (var col = 0; col < headers.Count; col++)
            {
                var value = col < row.Count ? row[col] : string.Empty;
                SetSafeTextCell(ws.Cell(rowIdx + 2, col + 1), value);
            }
        }

        // AgeGroup Excel dropdown validation on column 3 (C2:C500).
        var ageChoices = $"\"{labels.AgeAdult},{labels.AgeChild},{labels.AgeInfant}\"";
        var validation = ws.Range(2, 3, 500, 3).CreateDataValidation();
        validation.IgnoreBlanks = true;
        validation.InCellDropdown = true;
        validation.List(ageChoices, true);

        ws.SheetView.FreezeRows(1);
        ApplySafeColumnWidths(ws, headers.Count);

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return new SpreadsheetFileResult
        {
            Content = ms.ToArray(),
            ContentType = XlsxContentType,
            FileName = $"{safeBase}-template.xlsx"
        };
    }

    public SpreadsheetFileResult GenerateExport(
        string format,
        Wedding wedding,
        GuestAttendanceSummaryDto summary,
        IReadOnlyList<GuestGroup> groups,
        IReadOnlyList<GuestCustomField> customFields)
    {
        var normalizedFormat = NormalizeFormat(format);
        var lang = SupportedLanguages.NormalizeOrDefault(wedding.DefaultLanguage);
        var orderedCustom = customFields.OrderBy(f => f.DisplayOrder).ToList();
        var labels = GetLocalizedLabels(lang);

        var headers = new List<string>
        {
            labels.ColGroup,
            labels.ColGuestName,
            labels.ColAgeGroup,
            labels.ColPlusOne,
            labels.ColStatus,
            labels.ColDietaryNotes,
            labels.ColContactName,
            labels.ColPhone,
            labels.ColEmail,
            labels.ColSide,
            labels.ColInviteSent,
            labels.ColResponseSource,
            labels.ColRespondedAt,
            labels.ColGroupNote
        };
        headers.AddRange(orderedCustom.Select(f => f.Label));

        var rows = new List<List<string>>();
        foreach (var group in groups)
        {
            var orderedGuests = (group.Guests ?? []).OrderBy(g => g.DisplayOrder);
            foreach (var guest in orderedGuests)
            {
                var row = new List<string>
                {
                    group.Name,
                    guest.FullName,
                    FormatAgeGroup(guest.AgeGroup, labels),
                    guest.IsPlusOne ? labels.Yes : labels.No,
                    FormatStatus(guest.AttendanceStatus, labels),
                    guest.DietaryNotes ?? string.Empty,
                    group.ContactName ?? string.Empty,
                    group.Phone ?? string.Empty,
                    group.Email ?? string.Empty,
                    group.Side ?? string.Empty,
                    group.InviteSentAt.HasValue ? FormatDateTime(group.InviteSentAt.Value) : string.Empty,
                    FormatResponseSource(guest.ResponseSource, guest.UpdatedByUser?.Name, labels),
                    guest.RespondedAt.HasValue ? FormatDateTime(guest.RespondedAt.Value) : string.Empty,
                    group.GuestNote ?? string.Empty
                };

                foreach (var field in orderedCustom)
                {
                    row.Add(group.CustomValues is not null && group.CustomValues.TryGetValue(field.Key, out var customVal)
                        ? customVal
                        : string.Empty);
                }

                rows.Add(row);
            }
        }

        var safeBase = SlugifyFileName(wedding.Name, "guests");
        var dateStamp = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        if (normalizedFormat == "csv")
        {
            return new SpreadsheetFileResult
            {
                Content = BuildCsvBytes(headers, rows),
                ContentType = CsvContentType,
                FileName = $"{safeBase}-guests-{dateStamp}.csv"
            };
        }

        using var workbook = new XLWorkbook();

        // Worksheet 1: Summary
        var summaryWs = workbook.Worksheets.Add(labels.SheetSummary);
        WriteSummarySheet(summaryWs, wedding, summary, labels);

        // Worksheet 2: Guests
        var guestsWs = workbook.Worksheets.Add(labels.SheetGuests);
        for (var col = 0; col < headers.Count; col++)
        {
            var cell = guestsWs.Cell(1, col + 1);
            SetSafeTextCell(cell, headers[col]);
            StyleHeaderCell(cell);
        }

        for (var rowIdx = 0; rowIdx < rows.Count; rowIdx++)
        {
            var row = rows[rowIdx];
            for (var col = 0; col < row.Count; col++)
            {
                SetSafeTextCell(guestsWs.Cell(rowIdx + 2, col + 1), row[col]);
            }
        }

        guestsWs.SheetView.FreezeRows(1);
        ApplySafeColumnWidths(guestsWs, headers.Count);

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return new SpreadsheetFileResult
        {
            Content = ms.ToArray(),
            ContentType = XlsxContentType,
            FileName = $"{safeBase}-guests-{dateStamp}.xlsx"
        };
    }

    private static void WriteSummarySheet(
        IXLWorksheet ws,
        Wedding wedding,
        GuestAttendanceSummaryDto summary,
        LocalizedLabels labels)
    {
        SetSafeTextCell(ws.Cell(1, 1), labels.SummaryTitle);
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 15;
        ws.Cell(1, 1).Style.Font.FontColor = XLColor.FromHtml("#34332F");

        var metadataRows = new (string Label, string Value)[]
        {
            (labels.SummaryWedding, wedding.Name),
            (labels.SummaryDate, wedding.WeddingDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            (labels.SummaryLocation, wedding.Location),
            (labels.SummaryExportedAt, FormatDateTime(DateTime.UtcNow))
        };

        var r = 3;
        foreach (var (label, value) in metadataRows)
        {
            SetSafeTextCell(ws.Cell(r, 1), label);
            ws.Cell(r, 1).Style.Font.Bold = true;
            ws.Cell(r, 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#F8F6F2");
            SetSafeTextCell(ws.Cell(r, 2), value);
            r++;
        }

        r++;
        SetSafeTextCell(ws.Cell(r, 1), labels.SummaryMetricHeader);
        SetSafeTextCell(ws.Cell(r, 2), labels.SummaryCountHeader);
        StyleHeaderCell(ws.Cell(r, 1));
        StyleHeaderCell(ws.Cell(r, 2));
        r++;

        var metricRows = new (string Label, int Count)[]
        {
            (labels.SummaryTotalGroups, summary.TotalGroups),
            (labels.SummarySentGroups, summary.SentGroups),
            (labels.SummaryInvited, summary.InvitedCount),
            (labels.SummaryConfirmed, summary.ConfirmedCount),
            (labels.SummaryPending, summary.PendingCount),
            (labels.SummaryDeclined, summary.DeclinedCount),
            (labels.SummaryConfirmedAdults, summary.ConfirmedAdults),
            (labels.SummaryConfirmedChildren, summary.ConfirmedChildren),
            (labels.SummaryConfirmedInfants, summary.ConfirmedInfants),
            (labels.SummaryDietaryNotes, summary.DietaryNotesCount)
        };

        foreach (var (label, count) in metricRows)
        {
            SetSafeTextCell(ws.Cell(r, 1), label);
            ws.Cell(r, 2).Value = count;
            ws.Cell(r, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            r++;
        }

        ws.Column(1).Width = 34;
        ws.Column(2).Width = 32;
        try
        {
            ws.Columns(1, 2).AdjustToContents(1, r, 16, 48);
        }
        catch
        {
            // Fallback widths already set above for environments without system fonts.
        }
    }

    private static byte[] ReadBoundedBytes(Stream stream)
    {
        using var ms = new MemoryStream();
        var chunk = new byte[81920];
        long total = 0;
        int read;
        while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            total += read;
            if (total > MaxFileSizeBytes)
            {
                throw new ValidationException(
                    "The uploaded file exceeds the 5 MB limit.",
                    errorCode: "import_file_too_large",
                    title: "File too large");
            }
            ms.Write(chunk, 0, read);
        }
        return ms.ToArray();
    }

    private static (List<string> Headers, List<Dictionary<string, string>> Rows, List<string> Warnings) ParseCsv(byte[] buffer)
    {
        var text = Encoding.UTF8.GetString(buffer);
        if (text.Length > 0 && text[0] == '\uFEFF')
        {
            text = text[1..];
        }

        var delimiter = DetectCsvDelimiter(text);
        var records = ParseRfc4180(text, delimiter);
        var warnings = new List<string>();

        // Drop leading completely empty records.
        var nonEmptyRecords = records
            .Where(r => r.Any(cell => !string.IsNullOrWhiteSpace(cell)))
            .ToList();

        if (nonEmptyRecords.Count == 0)
        {
            return ([], [], warnings);
        }

        var headers = DeduplicateHeaders(nonEmptyRecords[0]);
        var rows = new List<Dictionary<string, string>>();

        for (var i = 1; i < nonEmptyRecords.Count; i++)
        {
            var record = nonEmptyRecords[i];
            if (record.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            if (rows.Count >= MaxDataRows)
            {
                throw new ValidationException(
                    $"Spreadsheets are limited to {MaxDataRows} guest rows per import.",
                    errorCode: "import_row_limit_exceeded",
                    title: "Too many rows");
            }

            var rowDict = new Dictionary<string, string>(headers.Count, StringComparer.Ordinal);
            for (var col = 0; col < headers.Count; col++)
            {
                rowDict[headers[col]] = col < record.Count ? record[col].Trim() : string.Empty;
            }
            rows.Add(rowDict);
        }

        return (headers, rows, warnings);
    }

    private static (List<string> Headers, List<Dictionary<string, string>> Rows, List<string> Warnings) ParseXlsx(byte[] buffer)
    {
        XLWorkbook workbook;
        try
        {
            using var ms = new MemoryStream(buffer);
            workbook = new XLWorkbook(ms);
        }
        catch (Exception ex) when (ex is InvalidDataException or FormatException or IOException or XmlException or OpenXmlPackageException or ArgumentException or NotSupportedException)
        {
            throw new ValidationException(
                "The uploaded Excel file could not be read. Please make sure it is a valid .xlsx workbook.",
                errorCode: "import_corrupt_file",
                title: "Invalid Excel file");
        }

        using (workbook)
        {
            var warnings = new List<string>();
            var ws = workbook.Worksheets.FirstOrDefault(w => w.RangeUsed() is not null);
            if (ws is null)
            {
                return ([], [], warnings);
            }

            var used = ws.RangeUsed()!;
            var firstRow = used.FirstRow().RowNumber();
            var lastRow = used.LastRow().RowNumber();
            var firstCol = used.FirstColumn().ColumnNumber();
            var lastCol = used.LastColumn().ColumnNumber();

            var rawHeaders = new List<string>(lastCol - firstCol + 1);
            for (var col = firstCol; col <= lastCol; col++)
            {
                rawHeaders.Add(ReadCellString(ws.Cell(firstRow, col)));
            }

            var headers = DeduplicateHeaders(rawHeaders);
            var rows = new List<Dictionary<string, string>>();

            for (var rowNum = firstRow + 1; rowNum <= lastRow; rowNum++)
            {
                var rowDict = new Dictionary<string, string>(headers.Count, StringComparer.Ordinal);
                var hasValue = false;

                for (var offset = 0; offset < headers.Count; offset++)
                {
                    var val = ReadCellString(ws.Cell(rowNum, firstCol + offset));
                    if (val.Length > 0)
                    {
                        hasValue = true;
                    }
                    rowDict[headers[offset]] = val;
                }

                if (!hasValue)
                {
                    continue;
                }

                if (rows.Count >= MaxDataRows)
                {
                    throw new ValidationException(
                        $"Spreadsheets are limited to {MaxDataRows} guest rows per import.",
                        errorCode: "import_row_limit_exceeded",
                        title: "Too many rows");
                }

                rows.Add(rowDict);
            }

            if (workbook.Worksheets.Count > 1)
            {
                warnings.Add($"Multiple sheets detected; reading '{ws.Name}'.");
            }

            return (headers, rows, warnings);
        }
    }

    private static string ReadCellString(IXLCell cell)
    {
        if (cell.IsEmpty())
        {
            return string.Empty;
        }

        try
        {
            return cell.GetFormattedString().Trim();
        }
        catch
        {
            return cell.Value.ToString().Trim();
        }
    }

    private static List<string> DeduplicateHeaders(IReadOnlyList<string> rawHeaders)
    {
        var result = new List<string>(rawHeaders.Count);
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < rawHeaders.Count; i++)
        {
            var baseName = string.IsNullOrWhiteSpace(rawHeaders[i])
                ? $"Column {i + 1}"
                : rawHeaders[i].Trim();

            if (!counts.TryGetValue(baseName, out var seen))
            {
                counts[baseName] = 1;
                result.Add(baseName);
            }
            else
            {
                var next = seen + 1;
                counts[baseName] = next;
                result.Add($"{baseName} ({next})");
            }
        }

        return result;
    }

    private static Dictionary<string, string?> BuildSuggestedMapping(
        IReadOnlyList<string> headers,
        IReadOnlyList<GuestCustomField> customFields)
    {
        var mapping = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var key in CanonicalKeys)
        {
            mapping[key] = null;
        }

        var normalizedHeaders = headers
            .Select(h => (Header: h, Normalized: NormalizeHeader(h)))
            .ToList();

        var usedHeaders = new HashSet<string>(StringComparer.Ordinal);

        // 1. Match existing custom fields first (by label or slug key).
        foreach (var field in customFields.OrderBy(f => f.DisplayOrder))
        {
            var normLabel = NormalizeHeader(field.Label);
            var normKey = NormalizeHeader(field.Key.Replace('_', ' '));
            var match = normalizedHeaders.FirstOrDefault(h =>
                !usedHeaders.Contains(h.Header) &&
                (h.Normalized == normLabel || h.Normalized == normKey));

            var targetKey = $"custom:{field.Key}";
            if (match.Header is not null)
            {
                mapping[targetKey] = match.Header;
                usedHeaders.Add(match.Header);
            }
            else
            {
                mapping[targetKey] = null;
            }
        }

        // 2. Exact synonym match for canonical fields.
        foreach (var key in CanonicalKeys)
        {
            var synonyms = HeaderSynonyms[key];
            var match = normalizedHeaders.FirstOrDefault(h =>
                !usedHeaders.Contains(h.Header) &&
                synonyms.Contains(h.Normalized, StringComparer.Ordinal));

            if (match.Header is not null)
            {
                mapping[key] = match.Header;
                usedHeaders.Add(match.Header);
            }
        }

        // 3. Fallback substring match for unmapped canonical fields (longest synonym first).
        foreach (var key in CanonicalKeys)
        {
            if (mapping[key] is not null)
            {
                continue;
            }

            var synonyms = HeaderSynonyms[key]
                .Where(s => s.Length >= 4)
                .OrderByDescending(s => s.Length)
                .ToArray();

            var match = normalizedHeaders.FirstOrDefault(h =>
                !usedHeaders.Contains(h.Header) &&
                synonyms.Any(s => h.Normalized.Contains(s, StringComparison.Ordinal)));

            if (match.Header is not null)
            {
                mapping[key] = match.Header;
                usedHeaders.Add(match.Header);
            }
        }

        return mapping;
    }

    private static string NormalizeHeader(string value)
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
        return NonAlphaNumSpaceRegex().Replace(lower, " ").Trim();
    }

    private static char DetectCsvDelimiter(string text)
    {
        var commas = 0;
        var semicolons = 0;
        var tabs = 0;
        var inQuotes = false;

        foreach (var ch in text)
        {
            if (ch == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (!inQuotes)
            {
                if (ch is '\r' or '\n')
                {
                    if (commas > 0 || semicolons > 0 || tabs > 0)
                    {
                        break;
                    }
                }
                else if (ch == ';')
                {
                    semicolons++;
                }
                else if (ch == ',')
                {
                    commas++;
                }
                else if (ch == '\t')
                {
                    tabs++;
                }
            }
        }

        if (semicolons > commas)
        {
            return ';';
        }
        if (commas > 0)
        {
            return ',';
        }
        if (tabs > 0)
        {
            return '\t';
        }
        return ',';
    }

    private static List<List<string>> ParseRfc4180(string text, char delimiter)
    {
        var records = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(ch);
                }
            }
            else
            {
                if (ch == '"' && field.Length == 0)
                {
                    inQuotes = true;
                }
                else if (ch == delimiter)
                {
                    row.Add(field.ToString());
                    field.Clear();
                }
                else if (ch == '\r')
                {
                    row.Add(field.ToString());
                    field.Clear();
                    records.Add(row);
                    row = new List<string>();
                    if (i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }
                }
                else if (ch == '\n')
                {
                    row.Add(field.ToString());
                    field.Clear();
                    records.Add(row);
                    row = new List<string>();
                }
                else
                {
                    field.Append(ch);
                }
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            records.Add(row);
        }

        return records;
    }

    private static byte[] BuildCsvBytes(IReadOnlyList<string> headers, IReadOnlyList<List<string>> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", headers.Select(EscapeCsvCell)));
        foreach (var row in rows)
        {
            sb.AppendLine(string.Join(",", row.Select(EscapeCsvCell)));
        }

        var bom = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var result = new byte[bom.Length + body.Length];
        Buffer.BlockCopy(bom, 0, result, 0, bom.Length);
        Buffer.BlockCopy(body, 0, result, bom.Length, body.Length);
        return result;
    }

    private static bool NeedsFormulaNeutralization(string value) =>
        value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r';

    private static string EscapeCsvCell(string? raw)
    {
        var value = raw ?? string.Empty;
        if (NeedsFormulaNeutralization(value))
        {
            value = "'" + value;
        }

        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r') || value.Contains(';'))
        {
            return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        return value;
    }

    private static void SetSafeTextCell(IXLCell cell, string? raw)
    {
        var text = raw ?? string.Empty;
        cell.Value = text;
        if (NeedsFormulaNeutralization(text))
        {
            cell.Style.IncludeQuotePrefix = true;
            cell.Style.NumberFormat.Format = "@";
        }
    }

    private static void StyleHeaderCell(IXLCell cell)
    {
        cell.Style.Font.Bold = true;
        cell.Style.Font.FontColor = XLColor.FromHtml("#34332F");
        cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#EAE3D9");
        cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        cell.Style.Border.BottomBorderColor = XLColor.FromHtml("#D6CBBF");
    }

    private static void ApplySafeColumnWidths(IXLWorksheet ws, int columnCount)
    {
        for (var col = 1; col <= columnCount; col++)
        {
            ws.Column(col).Width = 20;
        }

        try
        {
            ws.Columns(1, columnCount).AdjustToContents(1, 200, 12, 48);
        }
        catch
        {
            // Keep safe fallback widths if font metrics are unavailable on headless hosts.
        }
    }

    private static List<List<string>> BuildTemplateSampleRows(
        LocalizedLabels labels,
        IReadOnlyList<GuestCustomField> customFields)
    {
        var customBlanks = customFields.Select(f => f.DefaultValue ?? string.Empty).ToList();

        var row1 = new List<string>
        {
            labels.SampleFamilyGroup,
            labels.SampleFamilyMember1,
            labels.AgeAdult,
            labels.No,
            labels.SampleFamilyContact,
            "+55 11 99999-0001",
            "maria@example.com",
            labels.SampleSideBride,
            labels.SampleDietary
        };
        row1.AddRange(customBlanks);

        var row2 = new List<string>
        {
            labels.SampleFamilyGroup,
            labels.SampleFamilyMember2,
            labels.AgeChild,
            labels.No,
            labels.SampleFamilyContact,
            "+55 11 99999-0001",
            "",
            labels.SampleSideBride,
            ""
        };
        row2.AddRange(customBlanks);

        var row3 = new List<string>
        {
            labels.SampleSoloName,
            labels.SampleSoloName,
            labels.AgeAdult,
            labels.No,
            labels.SampleSoloName,
            "+55 11 98888-0002",
            "lucas@example.com",
            labels.SampleSideFriends,
            ""
        };
        row3.AddRange(customBlanks);

        return [row1, row2, row3];
    }

    private static string NormalizeFormat(string? format)
    {
        var normalized = string.IsNullOrWhiteSpace(format) ? "xlsx" : format.Trim().ToLowerInvariant();
        if (normalized is not "xlsx" and not "csv")
        {
            throw new ValidationException("Format must be either 'xlsx' or 'csv'.");
        }
        return normalized;
    }

    private static string FormatAgeGroup(AgeGroup ageGroup, LocalizedLabels labels) => ageGroup switch
    {
        AgeGroup.Child => labels.AgeChild,
        AgeGroup.Infant => labels.AgeInfant,
        _ => labels.AgeAdult
    };

    private static string FormatStatus(AttendanceStatus status, LocalizedLabels labels) => status switch
    {
        AttendanceStatus.Confirmed => labels.StatusConfirmed,
        AttendanceStatus.Declined => labels.StatusDeclined,
        _ => labels.StatusPending
    };

    private static string FormatResponseSource(ResponseSource? source, string? updatedByName, LocalizedLabels labels)
    {
        if (source == ResponseSource.GuestLink)
        {
            return labels.SourceGuestLink;
        }
        if (source == ResponseSource.Manual)
        {
            return string.IsNullOrWhiteSpace(updatedByName)
                ? labels.SourceManual
                : $"{labels.SourceManual} ({updatedByName})";
        }
        return string.Empty;
    }

    private static string FormatDateTime(DateTime utc) =>
        utc.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";

    private static string SlugifyFileName(string? name, string fallback)
    {
        var normalized = NormalizeHeader(name ?? string.Empty);
        var slug = normalized.Replace(' ', '-');
        if (slug.Length > 40)
        {
            slug = slug[..40].TrimEnd('-');
        }
        return string.IsNullOrWhiteSpace(slug) ? fallback : slug;
    }

    private static LocalizedLabels GetLocalizedLabels(string language) =>
        SupportedLanguages.NormalizeOrDefault(language) switch
        {
            SupportedLanguages.PortugueseBrazil => new LocalizedLabels(
                SheetSummary: "Resumo",
                SheetGuests: "Convidados",
                SummaryTitle: "Resumo da Lista de Convidados e Presença",
                SummaryWedding: "Casamento",
                SummaryDate: "Data",
                SummaryLocation: "Local",
                SummaryExportedAt: "Exportado em",
                SummaryMetricHeader: "Indicador",
                SummaryCountHeader: "Quantidade",
                SummaryTotalGroups: "Total de grupos",
                SummarySentGroups: "Convites enviados",
                SummaryInvited: "Convidados",
                SummaryConfirmed: "Confirmados",
                SummaryPending: "Aguardando resposta",
                SummaryDeclined: "Não poderão ir",
                SummaryConfirmedAdults: "Adultos confirmados",
                SummaryConfirmedChildren: "Crianças confirmadas",
                SummaryConfirmedInfants: "Bebês confirmados",
                SummaryDietaryNotes: "Notas alimentares",
                ColGroup: "Grupo",
                ColGuestName: "Nome do convidado",
                ColAgeGroup: "Faixa etária",
                ColPlusOne: "+1",
                ColStatus: "Presença",
                ColDietaryNotes: "Restrições alimentares",
                ColContactName: "Contato principal",
                ColPhone: "WhatsApp / Telefone",
                ColEmail: "Email",
                ColSide: "Lado / Etiqueta",
                ColInviteSent: "Convite enviado",
                ColResponseSource: "Origem da resposta",
                ColRespondedAt: "Respondido em",
                ColGroupNote: "Recado da família",
                AgeAdult: "Adulto",
                AgeChild: "Criança",
                AgeInfant: "Bebê",
                StatusConfirmed: "Confirmado",
                StatusPending: "Aguardando resposta",
                StatusDeclined: "Não vai",
                SourceGuestLink: "Link pessoal",
                SourceManual: "Manual",
                Yes: "Sim",
                No: "Não",
                SampleFamilyGroup: "Família Oliveira",
                SampleFamilyMember1: "Maria Oliveira",
                SampleFamilyMember2: "Pedro Oliveira",
                SampleFamilyContact: "Maria",
                SampleSoloName: "Lucas Silva",
                SampleSideBride: "Família da noiva",
                SampleSideFriends: "Amigos",
                SampleDietary: "Sem glúten"),
            SupportedLanguages.Spanish => new LocalizedLabels(
                SheetSummary: "Resumen",
                SheetGuests: "Invitados",
                SummaryTitle: "Resumen de Invitados y Asistencia",
                SummaryWedding: "Boda",
                SummaryDate: "Fecha",
                SummaryLocation: "Lugar",
                SummaryExportedAt: "Exportado el",
                SummaryMetricHeader: "Indicador",
                SummaryCountHeader: "Cantidad",
                SummaryTotalGroups: "Total de grupos",
                SummarySentGroups: "Invitaciones enviadas",
                SummaryInvited: "Invitados",
                SummaryConfirmed: "Confirmados",
                SummaryPending: "Esperando respuesta",
                SummaryDeclined: "No asistirán",
                SummaryConfirmedAdults: "Adultos confirmados",
                SummaryConfirmedChildren: "Niños confirmados",
                SummaryConfirmedInfants: "Bebés confirmados",
                SummaryDietaryNotes: "Notas alimentarias",
                ColGroup: "Grupo",
                ColGuestName: "Nombre del invitado",
                ColAgeGroup: "Grupo de edad",
                ColPlusOne: "+1",
                ColStatus: "Asistencia",
                ColDietaryNotes: "Notas alimentarias",
                ColContactName: "Contacto principal",
                ColPhone: "WhatsApp / Teléfono",
                ColEmail: "Email",
                ColSide: "Lado / Etiqueta",
                ColInviteSent: "Invitación enviada",
                ColResponseSource: "Origen de la respuesta",
                ColRespondedAt: "Respondido el",
                ColGroupNote: "Nota de la familia",
                AgeAdult: "Adulto",
                AgeChild: "Niño",
                AgeInfant: "Bebé",
                StatusConfirmed: "Confirmado",
                StatusPending: "Esperando respuesta",
                StatusDeclined: "No asiste",
                SourceGuestLink: "Enlace personal",
                SourceManual: "Manual",
                Yes: "Sí",
                No: "No",
                SampleFamilyGroup: "Familia Oliveira",
                SampleFamilyMember1: "María Oliveira",
                SampleFamilyMember2: "Pedro Oliveira",
                SampleFamilyContact: "María",
                SampleSoloName: "Lucas Silva",
                SampleSideBride: "Familia de la novia",
                SampleSideFriends: "Amigos",
                SampleDietary: "Sin gluten"),
            _ => new LocalizedLabels(
                SheetSummary: "Summary",
                SheetGuests: "Guests",
                SummaryTitle: "Guests & Attendance Summary",
                SummaryWedding: "Wedding",
                SummaryDate: "Date",
                SummaryLocation: "Location",
                SummaryExportedAt: "Exported at",
                SummaryMetricHeader: "Metric",
                SummaryCountHeader: "Count",
                SummaryTotalGroups: "Total groups",
                SummarySentGroups: "Invites sent",
                SummaryInvited: "Invited",
                SummaryConfirmed: "Confirmed going",
                SummaryPending: "Waiting for reply",
                SummaryDeclined: "Can't make it",
                SummaryConfirmedAdults: "Confirmed adults",
                SummaryConfirmedChildren: "Confirmed children",
                SummaryConfirmedInfants: "Confirmed infants",
                SummaryDietaryNotes: "Dietary notes",
                ColGroup: "Group",
                ColGuestName: "Guest Name",
                ColAgeGroup: "Age Group",
                ColPlusOne: "+1",
                ColStatus: "Attendance",
                ColDietaryNotes: "Dietary Notes",
                ColContactName: "Contact Name",
                ColPhone: "WhatsApp / Phone",
                ColEmail: "Email",
                ColSide: "Side / Tag",
                ColInviteSent: "Invite Sent",
                ColResponseSource: "Response Source",
                ColRespondedAt: "Responded At",
                ColGroupNote: "Group Note",
                AgeAdult: "Adult",
                AgeChild: "Child",
                AgeInfant: "Infant",
                StatusConfirmed: "Confirmed",
                StatusPending: "Waiting for reply",
                StatusDeclined: "Declined",
                SourceGuestLink: "Personal link",
                SourceManual: "Manual",
                Yes: "Yes",
                No: "No",
                SampleFamilyGroup: "Oliveira Family",
                SampleFamilyMember1: "Maria Oliveira",
                SampleFamilyMember2: "Pedro Oliveira",
                SampleFamilyContact: "Maria",
                SampleSoloName: "Lucas Silva",
                SampleSideBride: "Bride's family",
                SampleSideFriends: "Friends",
                SampleDietary: "Gluten-free")
        };

    private sealed record LocalizedLabels(
        string SheetSummary,
        string SheetGuests,
        string SummaryTitle,
        string SummaryWedding,
        string SummaryDate,
        string SummaryLocation,
        string SummaryExportedAt,
        string SummaryMetricHeader,
        string SummaryCountHeader,
        string SummaryTotalGroups,
        string SummarySentGroups,
        string SummaryInvited,
        string SummaryConfirmed,
        string SummaryPending,
        string SummaryDeclined,
        string SummaryConfirmedAdults,
        string SummaryConfirmedChildren,
        string SummaryConfirmedInfants,
        string SummaryDietaryNotes,
        string ColGroup,
        string ColGuestName,
        string ColAgeGroup,
        string ColPlusOne,
        string ColStatus,
        string ColDietaryNotes,
        string ColContactName,
        string ColPhone,
        string ColEmail,
        string ColSide,
        string ColInviteSent,
        string ColResponseSource,
        string ColRespondedAt,
        string ColGroupNote,
        string AgeAdult,
        string AgeChild,
        string AgeInfant,
        string StatusConfirmed,
        string StatusPending,
        string StatusDeclined,
        string SourceGuestLink,
        string SourceManual,
        string Yes,
        string No,
        string SampleFamilyGroup,
        string SampleFamilyMember1,
        string SampleFamilyMember2,
        string SampleFamilyContact,
        string SampleSoloName,
        string SampleSideBride,
        string SampleSideFriends,
        string SampleDietary);

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonAlphaNumSpaceRegex();
}
