using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using WeddingManager.Application.DTOs;
using WeddingManager.Domain.Constants;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Tests.Integration;

public class GuestImportExportIntegrationTests
{
    [Fact]
    public async Task ParseXlsxAndCsv_AccentedHeadersCustomFieldsAndSemicolonDelimiter()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();
        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "imp-parse@example.com", "Owner");
        using var client = factory.CreateAuthenticatedClient(owner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(client, "Boda & Casamento");

        // Create a wedding custom field to verify auto-mapping.
        var cfResp = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/custom-fields", new CreateGuestCustomFieldDto
        {
            Label = "Horário do Ônibus"
        });
        cfResp.EnsureSuccessStatusCode();
        var customField = (await cfResp.Content.ReadFromJsonAsync<GuestCustomFieldDto>())!;

        // 1. Parse .xlsx with accented PT-BR headers + custom field column
        byte[] xlsxBytes;
        using (var wb = new XLWorkbook())
        {
            var ws = wb.Worksheets.Add("Convidados");
            ws.Cell(1, 1).Value = "Família";
            ws.Cell(1, 2).Value = "Nome do Convidado";
            ws.Cell(1, 3).Value = "Faixa Etária";
            ws.Cell(1, 4).Value = "Telefone";
            ws.Cell(1, 5).Value = "Restrições Alimentares";
            ws.Cell(1, 6).Value = "Horário do Ônibus";

            ws.Cell(2, 1).Value = "Família Oliveira";
            ws.Cell(2, 2).Value = "João Oliveira";
            ws.Cell(2, 3).Value = "Adulto";
            ws.Cell(2, 4).Value = "(11) 99999-1111";
            ws.Cell(2, 5).Value = "Sem glúten";
            ws.Cell(2, 6).Value = "16h30";

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            xlsxBytes = ms.ToArray();
        }

        using (var content = CreateFileContent(xlsxBytes, "lista.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"))
        {
            using var resp = await client.PostAsync($"/api/weddings/{weddingId}/guests/import/parse", content);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var parsed = (await resp.Content.ReadFromJsonAsync<ParsedSpreadsheetDto>())!;
            Assert.Equal(1, parsed.TotalRowCount);
            Assert.Equal("Família", parsed.SuggestedMapping["group"]);
            Assert.Equal("Nome do Convidado", parsed.SuggestedMapping["guest_name"]);
            Assert.Equal("Faixa Etária", parsed.SuggestedMapping["age_group"]);
            Assert.Equal("Telefone", parsed.SuggestedMapping["phone"]);
            Assert.Equal("Restrições Alimentares", parsed.SuggestedMapping["dietary_notes"]);
            Assert.Equal("Horário do Ônibus", parsed.SuggestedMapping[$"custom:{customField.Key}"]);
        }

        // 2. Parse semicolon-delimited UTF-8 BOM CSV (Excel pt-BR/es default)
        var csvText = "Grupo;Convidado;Faixa Etária;Telefone;Email\n" +
                      "\"Família São José\";\"Ana, Maria\";Criança;+55 11 98888-2222;ana@example.com\n";
        byte[] csvBytes = [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csvText)];

        using (var content = CreateFileContent(csvBytes, "convidados.csv", "text/csv"))
        {
            using var resp = await client.PostAsync($"/api/weddings/{weddingId}/guests/import/parse", content);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var parsed = (await resp.Content.ReadFromJsonAsync<ParsedSpreadsheetDto>())!;
            Assert.Equal(1, parsed.TotalRowCount);
            Assert.Equal("Grupo", parsed.SuggestedMapping["group"]);
            Assert.Equal("Convidado", parsed.SuggestedMapping["guest_name"]);
            Assert.Equal("Família São José", parsed.RawRows[0]["Grupo"]);
            Assert.Equal("Ana, Maria", parsed.RawRows[0]["Convidado"]);
        }

        // 3. Parse comma-delimited CSV with English headers
        var enCsv = "Group,Guest Name,Age Group,Plus One,Side\n" +
                    "Smith Family,John Smith,Adult,No,Bride\n" +
                    "Smith Family,,Adult,Yes,Bride\n";
        using (var content = CreateFileContent(Encoding.UTF8.GetBytes(enCsv), "guests.csv", "text/csv"))
        {
            using var resp = await client.PostAsync($"/api/weddings/{weddingId}/guests/import/parse", content);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var parsed = (await resp.Content.ReadFromJsonAsync<ParsedSpreadsheetDto>())!;
            Assert.Equal(2, parsed.TotalRowCount);
            Assert.Equal("Group", parsed.SuggestedMapping["group"]);
            Assert.Equal("Guest Name", parsed.SuggestedMapping["guest_name"]);
            Assert.Equal("Plus One", parsed.SuggestedMapping["is_plus_one"]);
        }
    }

    [Fact]
    public async Task CommitImport_HandlesDuplicateSkipAndCreate_WithUniqueConfirmCodes()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();
        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "imp-commit@example.com", "Owner");
        using var client = factory.CreateAuthenticatedClient(owner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(client, "Commit Wedding");

        // Seed existing group
        var seedResp = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/groups", new CreateGuestGroupDto
        {
            Name = "Família Oliveira",
            Phone = "+55 11 99999-1111",
            Guests = [new GuestInputDto { FullName = "Carlos Oliveira", AgeGroup = AgeGroup.Adult }]
        });
        seedResp.EnsureSuccessStatusCode();

        // Commit with duplicatePolicy = "skip" (one match by normalized name without accent, one match by phone, one new)
        var skipResp = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/import/commit", new CommitGuestImportDto
        {
            DuplicatePolicy = "skip",
            Groups =
            [
                new ImportGuestGroupInputDto
                {
                    Name = "familia oliveira",
                    Guests = [new GuestInputDto { FullName = "Carlos Oliveira", AgeGroup = AgeGroup.Adult }]
                },
                new ImportGuestGroupInputDto
                {
                    Name = "Oliveira Clone",
                    Phone = "5511999991111",
                    Guests = [new GuestInputDto { FullName = "Maria Oliveira", AgeGroup = AgeGroup.Adult }]
                },
                new ImportGuestGroupInputDto
                {
                    Name = "Lucas Silva",
                    Phone = "+55 11 97777-3333",
                    Guests =
                    [
                        new GuestInputDto { FullName = "Lucas Silva", AgeGroup = AgeGroup.Adult },
                        new GuestInputDto { FullName = "", AgeGroup = AgeGroup.Adult, IsPlusOne = true }
                    ]
                }
            ]
        });
        Assert.Equal(HttpStatusCode.OK, skipResp.StatusCode);
        var skipResult = (await skipResp.Content.ReadFromJsonAsync<CommitGuestImportResultDto>())!;
        Assert.Equal(1, skipResult.CreatedGroupsCount);
        Assert.Equal(2, skipResult.CreatedGuestsCount);
        Assert.Equal(2, skipResult.SkippedGroupsCount);
        Assert.Equal(2, skipResult.Summary.TotalGroups);
        Assert.Equal(3, skipResult.Summary.InvitedCount);

        // Commit again with duplicatePolicy = "create"
        var createResp = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/import/commit", new CommitGuestImportDto
        {
            DuplicatePolicy = "create",
            Groups =
            [
                new ImportGuestGroupInputDto
                {
                    Name = "Família Oliveira",
                    Phone = "+55 11 99999-1111",
                    Guests = [new GuestInputDto { FullName = "Carlos Jr.", AgeGroup = AgeGroup.Child }]
                }
            ]
        });
        Assert.Equal(HttpStatusCode.OK, createResp.StatusCode);
        var createResult = (await createResp.Content.ReadFromJsonAsync<CommitGuestImportResultDto>())!;
        Assert.Equal(1, createResult.CreatedGroupsCount);
        Assert.Equal(0, createResult.SkippedGroupsCount);
        Assert.Equal(3, createResult.Summary.TotalGroups);

        // Ensure every created group has a distinct non-empty ConfirmCode
        var workspace = (await client.GetFromJsonAsync<GuestWorkspaceDto>($"/api/weddings/{weddingId}/guests"))!;
        var codes = workspace.Groups.Select(g => g.ConfirmCode).ToList();
        Assert.All(codes, c => Assert.False(string.IsNullOrWhiteSpace(c)));
        Assert.Equal(codes.Count, codes.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task ExportAndTemplate_NeutralizeFormulasIncludeSummaryAndAvoidRsvpAcronym()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();
        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "imp-export@example.com", "Owner");
        using var client = factory.CreateAuthenticatedClient(owner.Token);

        using var weddingResp = await client.PostAsJsonAsync("/api/Wedding/CreateWedding", new CreateWeddingDto
        {
            Name = "Ana & Pedro",
            WeddingDate = new DateOnly(2027, 10, 17),
            Location = "Itatiba",
            DefaultLanguage = SupportedLanguages.PortugueseBrazil
        });
        weddingResp.EnsureSuccessStatusCode();
        var weddingId = (await weddingResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Add custom field & groups (including dangerous formula-like strings)
        var cfResp = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/custom-fields", new CreateGuestCustomFieldDto
        {
            Label = "Mesa"
        });
        var cf = (await cfResp.Content.ReadFromJsonAsync<GuestCustomFieldDto>())!;

        var g1Resp = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/groups", new CreateGuestGroupDto
        {
            Name = "=CMD|' /C calc'!A0",
            Side = "Noiva",
            CustomValues = new Dictionary<string, string> { [cf.Key] = "@SUM(1+1)" },
            Guests =
            [
                new GuestInputDto { FullName = "+HYPERLINK(\"http://evil\")", AgeGroup = AgeGroup.Adult, DietaryNotes = "-alert(1)" }
            ]
        });
        var g1 = (await g1Resp.Content.ReadFromJsonAsync<GuestGroupResponseDto>())!;
        await client.PatchAsJsonAsync($"/api/weddings/{weddingId}/guests/groups/{g1.Id}/guests/{g1.Guests[0].Id}/status", new UpdateGuestStatusDto { Status = AttendanceStatus.Confirmed });

        var g2Resp = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/groups", new CreateGuestGroupDto
        {
            Name = "Amigos",
            Side = "Noivo",
            Guests = [new GuestInputDto { FullName = "Rafael", AgeGroup = AgeGroup.Child }]
        });
        g2Resp.EnsureSuccessStatusCode();

        // 1. Export full .xlsx (2 worksheets, text cells with HasFormula == false, no RSVP)
        var xlsxBytes = await client.GetByteArrayAsync($"/api/weddings/{weddingId}/guests/export?format=xlsx");
        using (var wb = new XLWorkbook(new MemoryStream(xlsxBytes)))
        {
            Assert.Equal(2, wb.Worksheets.Count);
            var summaryWs = wb.Worksheet(1);
            var guestsWs = wb.Worksheet(2);
            Assert.Equal("Resumo", summaryWs.Name);
            Assert.Equal("Convidados", guestsWs.Name);

            foreach (var cell in guestsWs.CellsUsed())
            {
                Assert.False(cell.HasFormula, $"Cell {cell.Address} unexpectedly parsed as formula.");
                Assert.DoesNotContain("rsvp", cell.GetString(), StringComparison.OrdinalIgnoreCase);
            }
            foreach (var cell in summaryWs.CellsUsed())
            {
                Assert.DoesNotContain("rsvp", cell.GetString(), StringComparison.OrdinalIgnoreCase);
            }

            // Formula-injection strings preserved as literal text
            Assert.Equal("=CMD|' /C calc'!A0", guestsWs.Cell(2, 1).GetString());
            Assert.Equal("+HYPERLINK(\"http://evil\")", guestsWs.Cell(2, 2).GetString());
            Assert.Equal("-alert(1)", guestsWs.Cell(2, 6).GetString());
            Assert.Equal("@SUM(1+1)", guestsWs.Cell(2, 15).GetString());
            Assert.Equal("Mesa", guestsWs.Cell(1, 15).GetString());
        }

        // 2. Export filtered .csv (UTF-8 BOM + leading quote formula neutralization + status filter)
        var csvBytes = await client.GetByteArrayAsync($"/api/weddings/{weddingId}/guests/export?format=csv&status=confirmed");
        Assert.True(csvBytes.Length >= 3);
        Assert.Equal(0xEF, csvBytes[0]);
        Assert.Equal(0xBB, csvBytes[1]);
        Assert.Equal(0xBF, csvBytes[2]);

        var csvText = Encoding.UTF8.GetString(csvBytes, 3, csvBytes.Length - 3);
        Assert.DoesNotContain("rsvp", csvText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("'=CMD|", csvText);
        Assert.Contains("'+HYPERLINK", csvText);
        Assert.Contains("'-alert(1)", csvText);
        Assert.Contains("'@SUM(1+1)", csvText);
        Assert.DoesNotContain("Rafael", csvText);

        // 3. Template .xlsx (localized headers, custom field column, data validation, no RSVP)
        var tplBytes = await client.GetByteArrayAsync($"/api/weddings/{weddingId}/guests/import/template?format=xlsx");
        using (var wb = new XLWorkbook(new MemoryStream(tplBytes)))
        {
            var ws = wb.Worksheet(1);
            Assert.Equal("Mesa", ws.Cell(1, 10).GetString());
            Assert.NotEmpty(ws.DataValidations);
            foreach (var cell in ws.CellsUsed())
            {
                Assert.DoesNotContain("rsvp", cell.GetString(), StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public async Task ParseImport_RejectsOversizedUnsupportedCorruptAndOverRowLimit()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();
        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "imp-limits@example.com", "Owner");
        using var client = factory.CreateAuthenticatedClient(owner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(client, "Limits Wedding");

        // Unsupported format
        using (var content = CreateFileContent(Encoding.UTF8.GetBytes("hello"), "notes.txt", "text/plain"))
        {
            using var resp = await client.PostAsync($"/api/weddings/{weddingId}/guests/import/parse", content);
            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
            var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("import_unsupported_format", json.GetProperty("errorCode").GetString());
        }

        // Corrupt .xlsx
        using (var content = CreateFileContent(Encoding.UTF8.GetBytes("not a zip"), "broken.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"))
        {
            using var resp = await client.PostAsync($"/api/weddings/{weddingId}/guests/import/parse", content);
            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
            var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("import_corrupt_file", json.GetProperty("errorCode").GetString());
        }

        // File > 5 MB
        var oversized = new byte[5 * 1024 * 1024 + 128];
        using (var content = CreateFileContent(oversized, "huge.csv", "text/csv"))
        {
            using var resp = await client.PostAsync($"/api/weddings/{weddingId}/guests/import/parse", content);
            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
            var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("import_file_too_large", json.GetProperty("errorCode").GetString());
        }

        // Row limit > 1,500 rows
        var sb = new StringBuilder();
        sb.AppendLine("Group,Guest Name");
        for (var i = 1; i <= 1501; i++)
        {
            sb.AppendLine($"Group {i},Guest {i}");
        }
        using (var content = CreateFileContent(Encoding.UTF8.GetBytes(sb.ToString()), "too-many.csv", "text/csv"))
        {
            using var resp = await client.PostAsync($"/api/weddings/{weddingId}/guests/import/parse", content);
            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
            var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("import_row_limit_exceeded", json.GetProperty("errorCode").GetString());
        }
    }

    [Fact]
    public async Task MemberRole_ForbiddenOnImport_AllowedOnExport()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();
        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "imp-owner@example.com", "Owner");
        var member = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "imp-member@example.com", "Member");

        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(ownerClient, "Role Gate Wedding");
        await ownerClient.PostAsJsonAsync($"/api/weddings/{weddingId}/members", new AddWeddingMemberDto
        {
            Email = member.User.Email,
            Role = WeddingRole.Member
        });

        using var memberClient = factory.CreateAuthenticatedClient(member.Token);

        using (var content = CreateFileContent(Encoding.UTF8.GetBytes("Group,Guest Name\nA,B\n"), "a.csv", "text/csv"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.PostAsync($"/api/weddings/{weddingId}/guests/import/parse", content)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/import/commit", new CommitGuestImportDto
        {
            Groups = [new ImportGuestGroupInputDto { Name = "Blocked", Guests = [new GuestInputDto { FullName = "Nope", AgeGroup = AgeGroup.Adult }] }]
        })).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.GetAsync($"/api/weddings/{weddingId}/guests/import/template?format=xlsx")).StatusCode);

        // Read-only Member can export
        Assert.Equal(HttpStatusCode.OK, (await memberClient.GetAsync($"/api/weddings/{weddingId}/guests/export?format=xlsx")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await memberClient.GetAsync($"/api/weddings/{weddingId}/guests/export?format=csv")).StatusCode);
    }

    private static MultipartFormDataContent CreateFileContent(byte[] bytes, string fileName, string contentType)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "file", fileName);
        return form;
    }
}
