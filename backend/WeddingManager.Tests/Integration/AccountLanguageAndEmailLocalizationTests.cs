using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WeddingManager.Application.DTOs;
using WeddingManager.Domain.Constants;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Tests.Integration;

public class AccountLanguageAndEmailLocalizationTests
{
    [Fact]
    public async Task RegisterLoginMeAndUpdateLanguage_PersistAcrossRequestsAndRejectUnsupportedCodes()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        // Register with explicit pt-BR preference
        using var ptRegisterResp = await anonClient.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Name = "Ana Silva",
            Email = "ana@example.com",
            Password = "Password123!",
            PreferredLanguage = SupportedLanguages.PortugueseBrazil
        });
        Assert.Equal(HttpStatusCode.OK, ptRegisterResp.StatusCode);
        var ptAuth = await ptRegisterResp.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(ptAuth);
        Assert.Equal(SupportedLanguages.PortugueseBrazil, ptAuth!.User.PreferredLanguage);

        // Login returns persisted pt-BR preference
        using var loginResp = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = "ana@example.com",
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var loggedIn = await loginResp.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(loggedIn);
        Assert.Equal(SupportedLanguages.PortugueseBrazil, loggedIn!.User.PreferredLanguage);

        // GET /api/auth/me returns persisted pt-BR preference
        using var anaClient = factory.CreateAuthenticatedClient(loggedIn.Token);
        var meBefore = await anaClient.GetFromJsonAsync<UserDto>("/api/auth/me");
        Assert.NotNull(meBefore);
        Assert.Equal(SupportedLanguages.PortugueseBrazil, meBefore!.PreferredLanguage);

        // PUT /api/account/language updates to es and persists
        using var updateResp = await anaClient.PutAsJsonAsync("/api/account/language", new UpdateLanguageDto
        {
            PreferredLanguage = SupportedLanguages.Spanish
        });
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updatedUser = await updateResp.Content.ReadFromJsonAsync<UserDto>();
        Assert.NotNull(updatedUser);
        Assert.Equal(SupportedLanguages.Spanish, updatedUser!.PreferredLanguage);

        var meAfter = await anaClient.GetFromJsonAsync<UserDto>("/api/auth/me");
        Assert.NotNull(meAfter);
        Assert.Equal(SupportedLanguages.Spanish, meAfter!.PreferredLanguage);

        // Register without preferredLanguage defaults to "en"
        var defaultUser = await WeddingManagerApiFactory.RegisterUserAsync(
            anonClient,
            "default@example.com",
            "Default User");
        Assert.Equal(SupportedLanguages.English, defaultUser.User.PreferredLanguage);

        // Unsupported codes return 400 validation_error
        foreach (var badCode in new[] { "fr", "pt-PT" })
        {
            using var badRegResp = await anonClient.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
            {
                Name = "Bad Lang",
                Email = $"bad-{badCode}@example.com",
                Password = "Password123!",
                PreferredLanguage = badCode
            });
            Assert.Equal(HttpStatusCode.BadRequest, badRegResp.StatusCode);
            var badRegJson = await badRegResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("validation_error", badRegJson.GetProperty("errorCode").GetString());
        }

        foreach (var badCode in new[] { "fr", "pt-PT", "" })
        {
            using var badUpdateResp = await anaClient.PutAsJsonAsync("/api/account/language", new UpdateLanguageDto
            {
                PreferredLanguage = badCode
            });
            Assert.Equal(HttpStatusCode.BadRequest, badUpdateResp.StatusCode);
            var badUpdateJson = await badUpdateResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("validation_error", badUpdateJson.GetProperty("errorCode").GetString());
        }
    }

    [Fact]
    public async Task PasswordResetEmails_AreLocalizedByUserPreferredLanguage()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        using (var r1 = await anonClient.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Name = "Bruna",
            Email = "bruna@example.com",
            Password = "Password123!",
            PreferredLanguage = "pt-BR"
        }))
        {
            r1.EnsureSuccessStatusCode();
        }

        using (var r2 = await anonClient.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Name = "Carlos",
            Email = "carlos@example.com",
            Password = "Password123!",
            PreferredLanguage = "es"
        }))
        {
            r2.EnsureSuccessStatusCode();
        }

        using var ptForgot = await anonClient.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequestDto
        {
            Email = "bruna@example.com"
        });
        Assert.Equal(HttpStatusCode.OK, ptForgot.StatusCode);

        using var esForgot = await anonClient.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequestDto
        {
            Email = "carlos@example.com"
        });
        Assert.Equal(HttpStatusCode.OK, esForgot.StatusCode);

        Assert.Equal(2, factory.EmailSender.SentEmails.Count);

        var ptMail = Assert.Single(factory.EmailSender.SentEmails, e => e.ToEmail == "bruna@example.com");
        Assert.Equal("Redefina sua senha do WedPilot", ptMail.Subject);
        Assert.Contains("lang=\"pt-BR\"", ptMail.HtmlBody);
        Assert.Contains("Redefinir senha", ptMail.HtmlBody);
        Assert.Contains("Espaço de Planejamento de Casamento", ptMail.HtmlBody);
        Assert.Contains("Olá Bruna", ptMail.PlainTextBody);

        var esMail = Assert.Single(factory.EmailSender.SentEmails, e => e.ToEmail == "carlos@example.com");
        Assert.Equal("Restablece tu contraseña de WedPilot", esMail.Subject);
        Assert.Contains("lang=\"es\"", esMail.HtmlBody);
        Assert.Contains("Restablecer contraseña", esMail.HtmlBody);
        Assert.Contains("Espacio de Planificación de Bodas", esMail.HtmlBody);
        Assert.Contains("Hola Carlos", esMail.PlainTextBody);
    }

    [Fact]
    public async Task WeddingInvitationEmails_PreferExistingInviteeLanguageAndFallbackToInviterLanguage()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        // Owner prefers pt-BR
        using var ownerReg = await anonClient.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Name = "Mariana",
            Email = "mariana@example.com",
            Password = "Password123!",
            PreferredLanguage = "pt-BR"
        });
        ownerReg.EnsureSuccessStatusCode();
        var owner = (await ownerReg.Content.ReadFromJsonAsync<AuthResponseDto>())!;

        // Existing invitee prefers Spanish
        using var inviteeReg = await anonClient.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Name = "Diego",
            Email = "diego@example.com",
            Password = "Password123!",
            PreferredLanguage = "es"
        });
        inviteeReg.EnsureSuccessStatusCode();

        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(ownerClient, "Jardim das Flores");

        // Invite existing Spanish user -> email should be in Spanish
        using var inviteExistingResp = await ownerClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/invitations",
            new CreateWeddingInvitationDto
            {
                Email = "diego@example.com",
                Role = WeddingRole.Planner
            });
        Assert.Equal(HttpStatusCode.OK, inviteExistingResp.StatusCode);

        // Invite unregistered email -> falls back to inviter's pt-BR
        using var inviteNewResp = await ownerClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/invitations",
            new CreateWeddingInvitationDto
            {
                Email = "newguest@example.com",
                Role = WeddingRole.Partner
            });
        Assert.Equal(HttpStatusCode.OK, inviteNewResp.StatusCode);

        var esInvite = Assert.Single(factory.EmailSender.SentEmails, e => e.ToEmail == "diego@example.com");
        Assert.Equal("Te invitaron a planificar Jardim das Flores en WedPilot", esInvite.Subject);
        Assert.Contains("lang=\"es\"", esInvite.HtmlBody);
        Assert.Contains("Organizador", esInvite.HtmlBody);
        Assert.Contains("Ver invitación", esInvite.HtmlBody);

        var ptInvite = Assert.Single(factory.EmailSender.SentEmails, e => e.ToEmail == "newguest@example.com");
        Assert.Equal("Você foi convidado(a) para planejar Jardim das Flores no WedPilot", ptInvite.Subject);
        Assert.Contains("lang=\"pt-BR\"", ptInvite.HtmlBody);
        Assert.Contains("Parceiro(a)", ptInvite.HtmlBody);
        Assert.Contains("Ver convite", ptInvite.HtmlBody);
    }
}
