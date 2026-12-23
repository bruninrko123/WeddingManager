using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WeddingManager.Application.DTOs;
using WeddingManager.Domain.Constants;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Tests.Integration;

public class GuestsAndAttendanceIntegrationTests
{
    [Fact]
    public async Task RolePermissions_OwnerPartnerPlannerManage_MemberReadOnly()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "guest-owner@example.com", "Owner");
        var partner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "guest-partner@example.com", "Partner");
        var planner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "guest-planner@example.com", "Planner");
        var member = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "guest-member@example.com", "Member");

        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(ownerClient, "Permissions Wedding");

        await ownerClient.PostAsJsonAsync($"/api/weddings/{weddingId}/members", new AddWeddingMemberDto { Email = partner.User.Email, Role = WeddingRole.Partner });
        await ownerClient.PostAsJsonAsync($"/api/weddings/{weddingId}/members", new AddWeddingMemberDto { Email = planner.User.Email, Role = WeddingRole.Planner });
        await ownerClient.PostAsJsonAsync($"/api/weddings/{weddingId}/members", new AddWeddingMemberDto { Email = member.User.Email, Role = WeddingRole.Member });

        using var partnerClient = factory.CreateAuthenticatedClient(partner.Token);
        using var plannerClient = factory.CreateAuthenticatedClient(planner.Token);
        using var memberClient = factory.CreateAuthenticatedClient(member.Token);

        // Owner creates a group
        using var createResp = await ownerClient.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/groups", new CreateGuestGroupDto
        {
            Name = "Oliveira Family",
            Guests = [new GuestInputDto { FullName = "Carlos Oliveira", AgeGroup = AgeGroup.Adult }]
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var group = (await createResp.Content.ReadFromJsonAsync<GuestGroupResponseDto>())!;

        // Partner and Planner can create custom fields / update groups
        using var partnerFieldResp = await partnerClient.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/custom-fields", new CreateGuestCustomFieldDto
        {
            Label = "Dress color"
        });
        Assert.Equal(HttpStatusCode.Created, partnerFieldResp.StatusCode);
        var field = (await partnerFieldResp.Content.ReadFromJsonAsync<GuestCustomFieldDto>())!;

        using var plannerSentResp = await plannerClient.PatchAsJsonAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}/sent", new SetInviteSentDto { IsSent = true });
        Assert.Equal(HttpStatusCode.OK, plannerSentResp.StatusCode);

        // Member has read-only ViewGuests access
        using var memberGetResp = await memberClient.GetAsync($"/api/weddings/{weddingId}/guests");
        Assert.Equal(HttpStatusCode.OK, memberGetResp.StatusCode);
        using var memberSettingsGetResp = await memberClient.GetAsync($"/api/weddings/{weddingId}/guests/settings");
        Assert.Equal(HttpStatusCode.OK, memberSettingsGetResp.StatusCode);

        // Member is forbidden from all mutations
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/groups", new CreateGuestGroupDto
        {
            Name = "Blocked",
            Guests = [new GuestInputDto { FullName = "Nope", AgeGroup = AgeGroup.Adult }]
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.PutAsJsonAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}", new UpdateGuestGroupDto
        {
            Name = "Blocked",
            Guests = [new GuestInputDto { Id = group.Guests[0].Id, FullName = "Carlos", AgeGroup = AgeGroup.Adult }]
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.DeleteAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.PostAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}/rotate-code", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.PatchAsJsonAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}/sent", new SetInviteSentDto { IsSent = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.PatchAsJsonAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}/guests/{group.Guests[0].Id}/status", new UpdateGuestStatusDto { Status = AttendanceStatus.Confirmed })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.PutAsJsonAsync($"/api/weddings/{weddingId}/guests/settings", new UpdateAttendanceSettingsDto())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/custom-fields", new CreateGuestCustomFieldDto { Label = "Table" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.PutAsJsonAsync($"/api/weddings/{weddingId}/guests/custom-fields/{field.Id}", new UpdateGuestCustomFieldDto { Label = "Table 2" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.DeleteAsync($"/api/weddings/{weddingId}/guests/custom-fields/{field.Id}")).StatusCode);
    }

    [Fact]
    public async Task GroupCrudKpisAndGuestReconciliation_PreservesAttendanceStatuses()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();
        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "kpi-owner@example.com", "Ana");
        using var client = factory.CreateAuthenticatedClient(owner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(client, "KPI Wedding");

        using var createResp = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/groups", new CreateGuestGroupDto
        {
            Name = "Silva Household",
            ContactName = "Maria",
            Phone = "11999998888",
            Side = "Bride",
            Guests =
            [
                new GuestInputDto { FullName = "Maria Silva", AgeGroup = AgeGroup.Adult, DietaryNotes = "Gluten-free" },
                new GuestInputDto { FullName = "Lucas Silva", AgeGroup = AgeGroup.Child },
                new GuestInputDto { FullName = "Baby Lia", AgeGroup = AgeGroup.Infant },
                new GuestInputDto { FullName = "Uncle Joao", AgeGroup = AgeGroup.Adult }
            ]
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var group = (await createResp.Content.ReadFromJsonAsync<GuestGroupResponseDto>())!;
        Assert.False(string.IsNullOrWhiteSpace(group.ConfirmCode));
        Assert.Equal(4, group.Guests.Count);

        // Manually confirm Maria (Adult), Lucas (Child), Lia (Infant); decline Uncle Joao
        await client.PatchAsJsonAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}/guests/{group.Guests[0].Id}/status", new UpdateGuestStatusDto { Status = AttendanceStatus.Confirmed });
        await client.PatchAsJsonAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}/guests/{group.Guests[1].Id}/status", new UpdateGuestStatusDto { Status = AttendanceStatus.Confirmed });
        await client.PatchAsJsonAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}/guests/{group.Guests[2].Id}/status", new UpdateGuestStatusDto { Status = AttendanceStatus.Confirmed });
        await client.PatchAsJsonAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}/guests/{group.Guests[3].Id}/status", new UpdateGuestStatusDto { Status = AttendanceStatus.Declined });
        await client.PatchAsJsonAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}/sent", new SetInviteSentDto { IsSent = true });

        // Reconcile: keep Maria & Lucas, remove Uncle Joao, add a new unnamed +1
        using var updateResp = await client.PutAsJsonAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}", new UpdateGuestGroupDto
        {
            Name = "Silva Family",
            ContactName = "Maria",
            Phone = "11999998888",
            Side = "Bride",
            Guests =
            [
                new GuestInputDto { Id = group.Guests[0].Id, FullName = "Maria Silva", AgeGroup = AgeGroup.Adult, DietaryNotes = "Gluten-free" },
                new GuestInputDto { Id = group.Guests[1].Id, FullName = "Lucas Silva", AgeGroup = AgeGroup.Child },
                new GuestInputDto { Id = group.Guests[2].Id, FullName = "Baby Lia", AgeGroup = AgeGroup.Infant },
                new GuestInputDto { FullName = "", AgeGroup = AgeGroup.Adult, IsPlusOne = true }
            ]
        });
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = (await updateResp.Content.ReadFromJsonAsync<GuestGroupResponseDto>())!;
        Assert.Equal("Silva Family", updated.Name);
        Assert.Equal(4, updated.Guests.Count);
        Assert.Equal(AttendanceStatus.Confirmed, updated.Guests.Single(g => g.Id == group.Guests[0].Id).AttendanceStatus);
        Assert.Equal(AttendanceStatus.Pending, updated.Guests.Single(g => g.IsPlusOne).AttendanceStatus);

        // Verify provenance on manual update + reset to Pending clears provenance
        var maria = updated.Guests.Single(g => g.Id == group.Guests[0].Id);
        Assert.Equal(ResponseSource.Manual, maria.ResponseSource);
        Assert.Equal(owner.User.Id, maria.UpdatedByUserId);
        Assert.Equal("Ana", maria.UpdatedByUserName);
        Assert.NotNull(maria.RespondedAt);

        using var resetResp = await client.PatchAsJsonAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}/guests/{group.Guests[2].Id}/status", new UpdateGuestStatusDto { Status = AttendanceStatus.Pending });
        Assert.Equal(HttpStatusCode.OK, resetResp.StatusCode);
        var afterReset = (await resetResp.Content.ReadFromJsonAsync<GuestGroupResponseDto>())!;
        var lia = afterReset.Guests.Single(g => g.Id == group.Guests[2].Id);
        Assert.Equal(AttendanceStatus.Pending, lia.AttendanceStatus);
        Assert.Null(lia.ResponseSource);
        Assert.Null(lia.UpdatedByUserId);
        Assert.Null(lia.RespondedAt);

        // Check KPIs
        var workspace = (await client.GetFromJsonAsync<GuestWorkspaceDto>($"/api/weddings/{weddingId}/guests"))!;
        Assert.Equal(1, workspace.Summary.TotalGroups);
        Assert.Equal(1, workspace.Summary.SentGroups);
        Assert.Equal(4, workspace.Summary.InvitedCount);
        Assert.Equal(2, workspace.Summary.ConfirmedCount);
        Assert.Equal(2, workspace.Summary.PendingCount);
        Assert.Equal(0, workspace.Summary.DeclinedCount);
        Assert.Equal(1, workspace.Summary.ConfirmedAdults);
        Assert.Equal(1, workspace.Summary.ConfirmedChildren);
        Assert.Equal(0, workspace.Summary.ConfirmedInfants);
        Assert.Equal(1, workspace.Summary.DietaryNotesCount);

        // Delete group
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}")).StatusCode);
        var emptyWorkspace = (await client.GetFromJsonAsync<GuestWorkspaceDto>($"/api/weddings/{weddingId}/guests"))!;
        Assert.Equal(0, emptyWorkspace.Summary.TotalGroups);
    }

    [Fact]
    public async Task CustomFields_SlugifyCollisionRenameAndCleanup()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();
        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "cf-owner@example.com", "Owner");
        using var client = factory.CreateAuthenticatedClient(owner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(client, "Custom Field Wedding");

        // Built-in key collision rejected
        using var builtInConflict = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/custom-fields", new CreateGuestCustomFieldDto
        {
            Label = "Contact name"
        });
        Assert.Equal(HttpStatusCode.Conflict, builtInConflict.StatusCode);
        var conflictJson = await builtInConflict.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("custom_field_key_conflict", conflictJson.GetProperty("errorCode").GetString());

        // Create accented field -> slugified key
        using var createResp = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/custom-fields", new CreateGuestCustomFieldDto
        {
            Label = "Horário do Ônibus",
            DefaultValue = "17h00"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var field = (await createResp.Content.ReadFromJsonAsync<GuestCustomFieldDto>())!;
        Assert.Equal("horario_do_onibus", field.Key);

        // Duplicate slug rejected
        using var dupResp = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/custom-fields", new CreateGuestCustomFieldDto
        {
            Label = "Horario do Onibus"
        });
        Assert.Equal(HttpStatusCode.Conflict, dupResp.StatusCode);

        // Rename preserves immutable key
        using var renameResp = await client.PutAsJsonAsync($"/api/weddings/{weddingId}/guests/custom-fields/{field.Id}", new UpdateGuestCustomFieldDto
        {
            Label = "Shuttle departure",
            DefaultValue = "5:00 PM"
        });
        Assert.Equal(HttpStatusCode.OK, renameResp.StatusCode);
        var renamed = (await renameResp.Content.ReadFromJsonAsync<GuestCustomFieldDto>())!;
        Assert.Equal("horario_do_onibus", renamed.Key);
        Assert.Equal("Shuttle departure", renamed.Label);

        // Save template referencing the custom token and group storing custom value
        await client.PutAsJsonAsync($"/api/weddings/{weddingId}/guests/settings", new UpdateAttendanceSettingsDto
        {
            ConfirmEnabled = true,
            AllowEditsBeforeDeadline = true,
            InviteMessageTemplate = "Hi {{contact_name}}! Shuttle: {{custom:horario_do_onibus}}."
        });

        using var groupResp = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/groups", new CreateGuestGroupDto
        {
            Name = "Bus Guests",
            CustomValues = new Dictionary<string, string> { [field.Key] = "16:30" },
            Guests = [new GuestInputDto { FullName = "Bea", AgeGroup = AgeGroup.Adult }]
        });
        groupResp.EnsureSuccessStatusCode();

        // Delete custom field -> scrubs template token and removes key from groups
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/weddings/{weddingId}/guests/custom-fields/{field.Id}")).StatusCode);

        var workspace = (await client.GetFromJsonAsync<GuestWorkspaceDto>($"/api/weddings/{weddingId}/guests"))!;
        Assert.Empty(workspace.CustomFields);
        Assert.DoesNotContain("{{custom:horario_do_onibus}}", workspace.Settings.InviteMessageTemplate ?? "");
        Assert.False(workspace.Groups[0].CustomValues.ContainsKey(field.Key));
    }

    [Fact]
    public async Task PublicConfirm_PartialSavePlusOneClosingAndCodeRotation()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();
        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "pub-owner@example.com", "Owner");
        using var client = factory.CreateAuthenticatedClient(owner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(client, "Garden Vows");

        using var createResp = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/groups", new CreateGuestGroupDto
        {
            Name = "Couple +1",
            ContactName = "Rafael",
            Guests =
            [
                new GuestInputDto { FullName = "Rafael Costa", AgeGroup = AgeGroup.Adult },
                new GuestInputDto { FullName = "", AgeGroup = AgeGroup.Adult, IsPlusOne = true }
            ]
        });
        var group = (await createResp.Content.ReadFromJsonAsync<GuestGroupResponseDto>())!;
        var originalCode = group.ConfirmCode;
        var rafaelId = group.Guests[0].Id;
        var plusOneId = group.Guests[1].Id;

        // Anonymous GET works
        var pubGet = (await anonClient.GetFromJsonAsync<PublicConfirmResponseDto>($"/api/confirm/{originalCode}"))!;
        Assert.True(pubGet.CanEdit);
        Assert.Equal("Garden Vows", pubGet.WeddingName);
        Assert.Equal(2, pubGet.Guests.Count);

        // Partial save: confirm Rafael (attempting to rename him should be ignored), leave +1 pending
        using var partialResp = await anonClient.PostAsJsonAsync($"/api/confirm/{originalCode}", new SubmitPublicConfirmDto
        {
            GuestNote = "Can't wait!",
            Guests =
            [
                new SubmitPublicConfirmGuestDto { Id = rafaelId, AttendanceStatus = AttendanceStatus.Confirmed, FullName = "Hacked Name", DietaryNotes = "Nut allergy" },
                new SubmitPublicConfirmGuestDto { Id = plusOneId, AttendanceStatus = AttendanceStatus.Pending }
            ]
        });
        Assert.Equal(HttpStatusCode.OK, partialResp.StatusCode);
        var afterPartial = (await partialResp.Content.ReadFromJsonAsync<PublicConfirmResponseDto>())!;
        Assert.Equal("Rafael Costa", afterPartial.Guests.Single(g => g.Id == rafaelId).FullName);
        Assert.Equal(AttendanceStatus.Confirmed, afterPartial.Guests.Single(g => g.Id == rafaelId).AttendanceStatus);
        Assert.Equal(AttendanceStatus.Pending, afterPartial.Guests.Single(g => g.Id == plusOneId).AttendanceStatus);
        Assert.Equal("Can't wait!", afterPartial.GuestNote);

        // Follow-up save fills +1 name
        using var plusOneResp = await anonClient.PostAsJsonAsync($"/api/confirm/{originalCode}", new SubmitPublicConfirmDto
        {
            Guests =
            [
                new SubmitPublicConfirmGuestDto { Id = plusOneId, AttendanceStatus = AttendanceStatus.Confirmed, FullName = "Clara Mendes" }
            ]
        });
        Assert.Equal(HttpStatusCode.OK, plusOneResp.StatusCode);
        var afterPlusOne = (await plusOneResp.Content.ReadFromJsonAsync<PublicConfirmResponseDto>())!;
        Assert.Equal("Clara Mendes", afterPlusOne.Guests.Single(g => g.Id == plusOneId).FullName);

        // Verify GuestLink provenance
        var workspace = (await client.GetFromJsonAsync<GuestWorkspaceDto>($"/api/weddings/{weddingId}/guests"))!;
        Assert.All(workspace.Groups[0].Guests, g => Assert.Equal(ResponseSource.GuestLink, g.ResponseSource));

        // AllowEditsBeforeDeadline = false blocks subsequent edits
        await client.PutAsJsonAsync($"/api/weddings/{weddingId}/guests/settings", new UpdateAttendanceSettingsDto
        {
            ConfirmEnabled = true,
            AllowEditsBeforeDeadline = false
        });
        using var editsBlocked = await anonClient.PostAsJsonAsync($"/api/confirm/{originalCode}", new SubmitPublicConfirmDto
        {
            Guests = [new SubmitPublicConfirmGuestDto { Id = rafaelId, AttendanceStatus = AttendanceStatus.Declined }]
        });
        Assert.Equal(HttpStatusCode.Conflict, editsBlocked.StatusCode);
        Assert.Equal("confirm_edits_disabled", (await editsBlocked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errorCode").GetString());

        // Past deadline blocks edits
        await client.PutAsJsonAsync($"/api/weddings/{weddingId}/guests/settings", new UpdateAttendanceSettingsDto
        {
            ConfirmEnabled = true,
            AllowEditsBeforeDeadline = true,
            ConfirmDeadline = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1))
        });
        using var deadlineBlocked = await anonClient.PostAsJsonAsync($"/api/confirm/{originalCode}", new SubmitPublicConfirmDto
        {
            Guests = [new SubmitPublicConfirmGuestDto { Id = rafaelId, AttendanceStatus = AttendanceStatus.Declined }]
        });
        Assert.Equal(HttpStatusCode.Conflict, deadlineBlocked.StatusCode);
        Assert.Equal("confirm_deadline_passed", (await deadlineBlocked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errorCode").GetString());

        // ConfirmEnabled = false blocks edits
        await client.PutAsJsonAsync($"/api/weddings/{weddingId}/guests/settings", new UpdateAttendanceSettingsDto
        {
            ConfirmEnabled = false,
            AllowEditsBeforeDeadline = true
        });
        using var disabledBlocked = await anonClient.PostAsJsonAsync($"/api/confirm/{originalCode}", new SubmitPublicConfirmDto
        {
            Guests = [new SubmitPublicConfirmGuestDto { Id = rafaelId, AttendanceStatus = AttendanceStatus.Declined }]
        });
        Assert.Equal(HttpStatusCode.Conflict, disabledBlocked.StatusCode);
        Assert.Equal("confirmations_closed", (await disabledBlocked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errorCode").GetString());

        // Rotate code invalidates old code and enables new code
        await client.PutAsJsonAsync($"/api/weddings/{weddingId}/guests/settings", new UpdateAttendanceSettingsDto
        {
            ConfirmEnabled = true,
            AllowEditsBeforeDeadline = true
        });
        using var rotateResp = await client.PostAsync($"/api/weddings/{weddingId}/guests/groups/{group.Id}/rotate-code", null);
        Assert.Equal(HttpStatusCode.OK, rotateResp.StatusCode);
        var rotated = (await rotateResp.Content.ReadFromJsonAsync<GuestGroupResponseDto>())!;
        Assert.NotEqual(originalCode, rotated.ConfirmCode);

        using var oldGet = await anonClient.GetAsync($"/api/confirm/{originalCode}");
        Assert.Equal(HttpStatusCode.NotFound, oldGet.StatusCode);
        Assert.Equal("confirm_link_not_found", (await oldGet.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errorCode").GetString());

        using var newGet = await anonClient.GetAsync($"/api/confirm/{rotated.ConfirmCode}");
        Assert.Equal(HttpStatusCode.OK, newGet.StatusCode);
    }

    [Fact]
    public async Task PublicConfirm_RateLimiterReturns429ProblemDetails()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var client = factory.CreateClient();

        HttpResponseMessage? throttled = null;
        for (var i = 0; i < 35; i++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/api/confirm/nonexistent-rate-limit-code");
            req.Headers.TryAddWithoutValidation("X-Forwarded-For", "198.51.100.42");
            var resp = await client.SendAsync(req);
            if (resp.StatusCode == HttpStatusCode.TooManyRequests)
            {
                throttled = resp;
                break;
            }
            resp.Dispose();
        }

        Assert.NotNull(throttled);
        using (throttled)
        {
            Assert.Equal("application/problem+json", throttled!.Content.Headers.ContentType?.MediaType);
            var json = await throttled.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(429, json.GetProperty("status").GetInt32());
            Assert.Equal("rate_limit_exceeded", json.GetProperty("errorCode").GetString());
        }
    }

    [Fact]
    public async Task OgConfirmEndpoint_ReturnsPrivacySafeLocalizedHtml()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();
        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "og-confirm@example.com", "Owner");
        using var client = factory.CreateAuthenticatedClient(owner.Token);

        using var createWeddingResp = await client.PostAsJsonAsync("/api/Wedding/CreateWedding", new CreateWeddingDto
        {
            Name = "Sofia & <Diego>",
            WeddingDate = new DateOnly(2027, 10, 2),
            Location = "Secret Venue Address",
            DefaultLanguage = SupportedLanguages.PortugueseBrazil
        });
        createWeddingResp.EnsureSuccessStatusCode();
        var weddingId = (await createWeddingResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var createGroupResp = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/guests/groups", new CreateGuestGroupDto
        {
            Name = "Super Private Family Name",
            ContactName = "Secret Contact Person",
            Phone = "+5511988887777",
            Email = "secret-family@example.com",
            Guests = [new GuestInputDto { FullName = "Hidden Guest Fullname", AgeGroup = AgeGroup.Adult }]
        });
        var group = (await createGroupResp.Content.ReadFromJsonAsync<GuestGroupResponseDto>())!;

        using var ogResp = await anonClient.GetAsync($"/api/og/confirm?code={Uri.EscapeDataString(group.ConfirmCode)}");
        Assert.Equal(HttpStatusCode.OK, ogResp.StatusCode);
        Assert.Equal("text/html", ogResp.Content.Headers.ContentType?.MediaType);
        Assert.Equal(true, ogResp.Headers.CacheControl?.NoStore);

        var html = await ogResp.Content.ReadAsStringAsync();
        Assert.Contains("name=\"robots\" content=\"noindex, nofollow\"", html);
        Assert.Contains("property=\"og:locale\" content=\"pt_BR\"", html);
        Assert.Contains("Sofia &amp; &lt;Diego&gt;", html);
        Assert.Contains("Confirmar presença — Sofia & <Diego>", WebUtility.HtmlDecode(html));
        Assert.DoesNotContain("RSVP", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Super Private Family Name", html);
        Assert.DoesNotContain("Secret Contact Person", html);
        Assert.DoesNotContain("Hidden Guest Fullname", html);
        Assert.DoesNotContain("988887777", html);
        Assert.DoesNotContain("secret-family@example.com", html);
        Assert.DoesNotContain("Secret Venue Address", html);
        Assert.DoesNotContain("Confirmed", html);
        Assert.DoesNotContain("Pending", html);

        // Invalid code returns neutral fallback without echoing the code
        using var fallbackReq = new HttpRequestMessage(HttpMethod.Get, "/api/og/confirm?code=secret-invalid-xyz-99");
        fallbackReq.Headers.TryAddWithoutValidation("Accept-Language", "es-ES,es;q=0.9");
        using var fallbackResp = await anonClient.SendAsync(fallbackReq);
        Assert.Equal(HttpStatusCode.OK, fallbackResp.StatusCode);
        var fallbackHtml = await fallbackResp.Content.ReadAsStringAsync();
        Assert.Contains("property=\"og:locale\" content=\"es_ES\"", fallbackHtml);
        Assert.Contains("Invitación de Boda — WedPilot", WebUtility.HtmlDecode(fallbackHtml));
        Assert.DoesNotContain("secret-invalid-xyz-99", fallbackHtml);
    }
}
