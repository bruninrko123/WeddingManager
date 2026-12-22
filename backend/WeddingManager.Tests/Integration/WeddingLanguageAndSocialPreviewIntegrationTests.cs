using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WeddingManager.Application.DTOs;
using WeddingManager.Domain.Constants;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Tests.Integration;

public class WeddingLanguageAndSocialPreviewIntegrationTests
{
    [Fact]
    public async Task CreateAndUpdateWedding_DefaultLanguageInheritanceValidationAndPreservation()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        using var regResp = await anonClient.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Name = "Camila",
            Email = "camila@example.com",
            Password = "Password123!",
            PreferredLanguage = SupportedLanguages.PortugueseBrazil
        });
        regResp.EnsureSuccessStatusCode();
        var auth = (await regResp.Content.ReadFromJsonAsync<AuthResponseDto>())!;
        using var client = factory.CreateAuthenticatedClient(auth.Token);

        // Omit defaultLanguage -> inherits creator's PreferredLanguage (pt-BR)
        var inheritedWeddingId = await WeddingManagerApiFactory.CreateWeddingAsync(client, "Inherited Lang Wedding");

        var inherited = await client.GetFromJsonAsync<WeddingResponseDto>($"/api/Wedding/GetWeddingById/{inheritedWeddingId}");
        Assert.NotNull(inherited);
        Assert.Equal(SupportedLanguages.PortugueseBrazil, inherited!.DefaultLanguage);

        var allWeddings = await client.GetFromJsonAsync<List<WeddingResponseDto>>("/api/Wedding/GetAllWeddings");
        Assert.NotNull(allWeddings);
        Assert.Contains(allWeddings!, w => w.Id == inheritedWeddingId && w.DefaultLanguage == SupportedLanguages.PortugueseBrazil);

        // Explicit valid defaultLanguage overrides creator preference
        using var esCreateResp = await client.PostAsJsonAsync("/api/Wedding/CreateWedding", new CreateWeddingDto
        {
            Name = "Boda Sol",
            WeddingDate = new DateOnly(2027, 8, 20),
            Location = "Madrid",
            DefaultLanguage = SupportedLanguages.Spanish
        });
        Assert.Equal(HttpStatusCode.Created, esCreateResp.StatusCode);
        var esWeddingId = (await esCreateResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var esWedding = await client.GetFromJsonAsync<WeddingResponseDto>($"/api/Wedding/GetWeddingById/{esWeddingId}");
        Assert.Equal(SupportedLanguages.Spanish, esWedding!.DefaultLanguage);

        // Unsupported defaultLanguage on create returns 400 validation_error
        using var badCreateResp = await client.PostAsJsonAsync("/api/Wedding/CreateWedding", new CreateWeddingDto
        {
            Name = "Invalid Lang",
            WeddingDate = new DateOnly(2027, 8, 20),
            Location = "Paris",
            DefaultLanguage = "fr"
        });
        Assert.Equal(HttpStatusCode.BadRequest, badCreateResp.StatusCode);
        var badCreateJson = await badCreateResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("validation_error", badCreateJson.GetProperty("errorCode").GetString());

        // Update defaultLanguage to en
        using var updateResp = await client.PutAsJsonAsync($"/api/Wedding/UpdateWedding/{esWeddingId}", new UpdateWeddingDto
        {
            Name = "Boda Sol Updated",
            WeddingDate = new DateOnly(2027, 8, 21),
            Location = "Barcelona",
            DefaultLanguage = SupportedLanguages.English
        });
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var afterUpdate = await client.GetFromJsonAsync<WeddingResponseDto>($"/api/Wedding/GetWeddingById/{esWeddingId}");
        Assert.Equal(SupportedLanguages.English, afterUpdate!.DefaultLanguage);

        // Update omitting defaultLanguage preserves existing en
        using var preserveResp = await client.PutAsJsonAsync($"/api/Wedding/UpdateWedding/{esWeddingId}", new UpdateWeddingDto
        {
            Name = "Boda Sol Preserved",
            WeddingDate = new DateOnly(2027, 8, 22),
            Location = "Valencia",
            DefaultLanguage = null
        });
        Assert.Equal(HttpStatusCode.OK, preserveResp.StatusCode);
        var afterPreserve = await client.GetFromJsonAsync<WeddingResponseDto>($"/api/Wedding/GetWeddingById/{esWeddingId}");
        Assert.Equal(SupportedLanguages.English, afterPreserve!.DefaultLanguage);

        // Unsupported defaultLanguage on update returns 400 validation_error
        using var badUpdateResp = await client.PutAsJsonAsync($"/api/Wedding/UpdateWedding/{esWeddingId}", new UpdateWeddingDto
        {
            Name = "Bad Update",
            WeddingDate = new DateOnly(2027, 8, 22),
            Location = "Lisbon",
            DefaultLanguage = "pt-PT"
        });
        Assert.Equal(HttpStatusCode.BadRequest, badUpdateResp.StatusCode);
        var badUpdateJson = await badUpdateResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("validation_error", badUpdateJson.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task InvitationEmail_UsesWeddingDefaultLanguageForNewGuestsAndUserLanguageForExistingUsers()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        // Owner prefers English
        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "owner-en@example.com", "Owner En");

        // Existing invitee prefers pt-BR
        using var ptRegResp = await anonClient.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Name = "Sofia",
            Email = "sofia-pt@example.com",
            Password = "Password123!",
            PreferredLanguage = SupportedLanguages.PortugueseBrazil
        });
        ptRegResp.EnsureSuccessStatusCode();

        // Create wedding whose default language is Spanish
        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);
        using var createResp = await ownerClient.PostAsJsonAsync("/api/Wedding/CreateWedding", new CreateWeddingDto
        {
            Name = "Fiesta de Amor",
            WeddingDate = new DateOnly(2027, 9, 10),
            Location = "Seville",
            DefaultLanguage = SupportedLanguages.Spanish
        });
        createResp.EnsureSuccessStatusCode();
        var weddingId = (await createResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Invite unregistered email -> should use wedding.DefaultLanguage (es), NOT owner's en
        using var newGuestInviteResp = await ownerClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/invitations",
            new CreateWeddingInvitationDto
            {
                Email = "unregistered-guest@example.com",
                Role = WeddingRole.Member
            });
        Assert.Equal(HttpStatusCode.OK, newGuestInviteResp.StatusCode);
        var newGuestDto = (await newGuestInviteResp.Content.ReadFromJsonAsync<WeddingInvitationDto>())!;

        // Invite existing pt-BR user -> should prefer existing user's pt-BR
        using var existingInviteResp = await ownerClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/invitations",
            new CreateWeddingInvitationDto
            {
                Email = "sofia-pt@example.com",
                Role = WeddingRole.Planner
            });
        Assert.Equal(HttpStatusCode.OK, existingInviteResp.StatusCode);

        var esEmail = Assert.Single(factory.EmailSender.SentEmails, e => e.ToEmail == "unregistered-guest@example.com");
        Assert.Contains("lang=\"es\"", esEmail.HtmlBody);

        var ptEmail = Assert.Single(factory.EmailSender.SentEmails, e => e.ToEmail == "sofia-pt@example.com");
        Assert.Contains("lang=\"pt-BR\"", ptEmail.HtmlBody);

        // Preview exposes wedding defaultLanguage
        var token = WeddingManagerApiFactory.ExtractQueryParam(newGuestDto.InviteUrl!, "token");
        var preview = await anonClient.GetFromJsonAsync<InvitationPreviewDto>($"/api/invitations/preview?token={Uri.EscapeDataString(token)}");
        Assert.NotNull(preview);
        Assert.Equal(SupportedLanguages.Spanish, preview!.DefaultLanguage);
    }

    [Fact]
    public async Task OgJoinEndpoint_ReturnsLocalizedEncodedPrivacySafeHtmlAndHonorsOverrides()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "secret-owner@example.com", "Secret Owner Name");
        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);

        using var createResp = await ownerClient.PostAsJsonAsync("/api/Wedding/CreateWedding", new CreateWeddingDto
        {
            Name = "Ana & <Pedro> \"2027\"",
            WeddingDate = new DateOnly(2027, 11, 22),
            Location = "Super Secret Villa Address",
            DefaultLanguage = SupportedLanguages.PortugueseBrazil
        });
        createResp.EnsureSuccessStatusCode();
        var weddingId = (await createResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var shareResp = await ownerClient.PostAsync($"/api/weddings/{weddingId}/share-link", null);
        shareResp.EnsureSuccessStatusCode();
        var shareLink = (await shareResp.Content.ReadFromJsonAsync<WeddingShareLinkDto>())!;
        var code = WeddingManagerApiFactory.ExtractQueryParam(shareLink.ShareUrl!, "code");

        // Active link uses wedding.DefaultLanguage (pt-BR) and encodes wedding name
        using var ptResp = await anonClient.GetAsync($"/api/og/join?code={Uri.EscapeDataString(code)}");
        Assert.Equal(HttpStatusCode.OK, ptResp.StatusCode);
        Assert.Equal("text/html", ptResp.Content.Headers.ContentType?.MediaType);
        Assert.Equal("utf-8", ptResp.Content.Headers.ContentType?.CharSet);
        Assert.Equal(true, ptResp.Headers.CacheControl?.Public);
        Assert.Equal(TimeSpan.FromSeconds(300), ptResp.Headers.CacheControl?.MaxAge);

        var ptHtml = await ptResp.Content.ReadAsStringAsync();
        Assert.Contains("name=\"robots\" content=\"noindex, nofollow\"", ptHtml);
        Assert.Contains("property=\"og:locale\" content=\"pt_BR\"", ptHtml);
        Assert.Contains("property=\"og:locale:alternate\" content=\"en_US\"", ptHtml);
        Assert.Contains("property=\"og:locale:alternate\" content=\"es_ES\"", ptHtml);
        Assert.Contains("Participar de Ana &amp; &lt;Pedro&gt; &quot;2027&quot; no WedPilot", ptHtml);
        Assert.Contains("http://localhost:4200/images/og-preview.jpg", ptHtml);
        Assert.DoesNotContain("Super Secret Villa Address", ptHtml);
        Assert.DoesNotContain("2027-11-22", ptHtml);
        Assert.DoesNotContain("Secret Owner Name", ptHtml);

        // ?lang=es overrides wedding default language
        var esHtml = await anonClient.GetStringAsync($"/api/og/join?code={Uri.EscapeDataString(code)}&lang=es");
        Assert.Contains("property=\"og:locale\" content=\"es_ES\"", esHtml);
        Assert.Contains("Ana &amp; &lt;Pedro&gt; &quot;2027&quot;", esHtml);
        Assert.Contains("Únete a Ana & <Pedro> \"2027\" en WedPilot", WebUtility.HtmlDecode(esHtml));

        // Invalid code returns generic branded fallback honoring Accept-Language without leaking code
        using var fallbackReq = new HttpRequestMessage(HttpMethod.Get, "/api/og/join?code=invalid-secret-code-xyz");
        fallbackReq.Headers.TryAddWithoutValidation("Accept-Language", "pt-BR,pt;q=0.9");
        using var fallbackResp = await anonClient.SendAsync(fallbackReq);
        Assert.Equal(HttpStatusCode.OK, fallbackResp.StatusCode);
        var fallbackHtml = await fallbackResp.Content.ReadAsStringAsync();
        Assert.Contains("property=\"og:locale\" content=\"pt_BR\"", fallbackHtml);
        Assert.Contains("Convite de Casamento — WedPilot", WebUtility.HtmlDecode(fallbackHtml));
        Assert.DoesNotContain("invalid-secret-code-xyz", fallbackHtml);
    }

    [Fact]
    public async Task OgInviteEndpoint_ReturnsPrivacySafeLocalizedHtmlWithoutLeakingPii()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "inviter@example.com", "Inviter Private Name");
        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);

        using var createResp = await ownerClient.PostAsJsonAsync("/api/Wedding/CreateWedding", new CreateWeddingDto
        {
            Name = "Secret Garden Celebration",
            WeddingDate = new DateOnly(2027, 5, 14),
            Location = "Hidden Estate",
            DefaultLanguage = SupportedLanguages.Spanish
        });
        createResp.EnsureSuccessStatusCode();
        var weddingId = (await createResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var inviteResp = await ownerClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/invitations",
            new CreateWeddingInvitationDto
            {
                Email = "private-invitee@example.com",
                Role = WeddingRole.Partner
            });
        inviteResp.EnsureSuccessStatusCode();
        var inviteDto = (await inviteResp.Content.ReadFromJsonAsync<WeddingInvitationDto>())!;
        var token = WeddingManagerApiFactory.ExtractQueryParam(inviteDto.InviteUrl!, "token");

        using var ogResp = await anonClient.GetAsync($"/api/og/invite?token={Uri.EscapeDataString(token)}");
        Assert.Equal(HttpStatusCode.OK, ogResp.StatusCode);
        Assert.Equal("text/html", ogResp.Content.Headers.ContentType?.MediaType);
        Assert.Equal(true, ogResp.Headers.CacheControl?.NoStore);

        var html = await ogResp.Content.ReadAsStringAsync();
        Assert.Contains("name=\"robots\" content=\"noindex, nofollow\"", html);
        Assert.Contains("property=\"og:locale\" content=\"es_ES\"", html);
        Assert.Contains("Tienes una invitación para colaborar en WedPilot", WebUtility.HtmlDecode(html));
        Assert.DoesNotContain("private-invitee@example.com", html);
        Assert.DoesNotContain("Inviter Private Name", html);
        Assert.DoesNotContain("Partner", html);
        Assert.DoesNotContain("Pareja", html);
        Assert.DoesNotContain("Secret Garden Celebration", html);
        Assert.DoesNotContain("Hidden Estate", html);
        Assert.DoesNotContain(token, html);
    }

    [Fact]
    public async Task OgHomeEndpoint_HonorsQueryLangAndAcceptLanguage()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        // Explicit ?lang=es
        var esHtml = await anonClient.GetStringAsync("/api/og/home?lang=es");
        Assert.Contains("property=\"og:locale\" content=\"es_ES\"", esHtml);
        Assert.Contains("WedPilot — Planificación de Bodas", WebUtility.HtmlDecode(esHtml));

        // Weighted Accept-Language picks pt-BR (0.9) over en (0.5) and ignores unsupported fr (1.0)
        using var acceptReq = new HttpRequestMessage(HttpMethod.Get, "/api/og/home");
        acceptReq.Headers.TryAddWithoutValidation("Accept-Language", "fr;q=1.0, en;q=0.5, pt-BR;q=0.9");
        using var acceptResp = await anonClient.SendAsync(acceptReq);
        Assert.Equal(HttpStatusCode.OK, acceptResp.StatusCode);
        var ptHtml = await acceptResp.Content.ReadAsStringAsync();
        Assert.Contains("property=\"og:locale\" content=\"pt_BR\"", ptHtml);
        Assert.Contains("WedPilot — Planejamento de Casamento", WebUtility.HtmlDecode(ptHtml));

        // Default fallback without headers -> en_US
        var enHtml = await anonClient.GetStringAsync("/api/og/home");
        Assert.Contains("property=\"og:locale\" content=\"en_US\"", enHtml);
        Assert.Contains("WedPilot — Wedding Planning", WebUtility.HtmlDecode(enHtml));
    }
}
