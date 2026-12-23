using System.Globalization;
using System.Net;
using System.Text;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.Options;
using WeddingManager.Application.Security;
using WeddingManager.Domain.Constants;

namespace WeddingManager.Application.Services;

/// <summary>
/// Generates privacy-safe, localized Open Graph / Twitter Card HTML previews for social crawlers.
/// </summary>
public class SocialPreviewService
{
    private const string OgImageWidth = "1200";
    private const string OgImageHeight = "630";

    private readonly WeddingJoinLinkService _joinLinkService;
    private readonly IWeddingInvitationRepository _invitationRepository;
    private readonly IGuestGroupRepository _guestGroupRepository;
    private readonly IUserRepository _userRepository;
    private readonly AppSettings _appSettings;

    public SocialPreviewService(
        WeddingJoinLinkService joinLinkService,
        IWeddingInvitationRepository invitationRepository,
        IGuestGroupRepository guestGroupRepository,
        IUserRepository userRepository,
        AppSettings appSettings)
    {
        _joinLinkService = joinLinkService;
        _invitationRepository = invitationRepository;
        _guestGroupRepository = guestGroupRepository;
        _userRepository = userRepository;
        _appSettings = appSettings;
    }

    /// <summary>
    /// Builds an Open Graph HTML document for a shareable <c>/join?code=...</c> link.
    /// Exposes only the wedding name when active and never leaks private wedding details.
    /// </summary>
    public async Task<string> BuildJoinPreviewAsync(
        string? code,
        string? explicitLang,
        string? acceptLanguageHeader)
    {
        var frontendUrl = _appSettings.GetNormalizedFrontendUrl();
        var preview = await _joinLinkService.PreviewShareLinkAsync(code);
        var acceptLang = ParseAcceptLanguage(acceptLanguageHeader);

        if (preview.IsActive)
        {
            var language = ResolveLanguage(explicitLang, preview.DefaultLanguage, acceptLang);
            var (title, description) = language switch
            {
                SupportedLanguages.PortugueseBrazil => (
                    $"Participar de {preview.WeddingName} no WedPilot",
                    "Solicite acesso ao espaço deste casamento. Detalhes privados ficam ocultos até a aprovação."),
                SupportedLanguages.Spanish => (
                    $"Únete a {preview.WeddingName} en WedPilot",
                    "Solicita acceso a este espacio de boda. Los detalles privados permanecen ocultos hasta su aprobación."),
                _ => (
                    $"Join {preview.WeddingName} on WedPilot",
                    "Request to join this wedding workspace. Private details stay hidden until approved.")
            };

            var pageUrl = $"{frontendUrl}/join?code={Uri.EscapeDataString(code!.Trim())}";
            return BuildHtmlDocument(language, title, description, pageUrl, frontendUrl, includeNoIndex: true);
        }

        var fallbackLanguage = ResolveLanguage(explicitLang, acceptLang);
        var (fallbackTitle, fallbackDescription) = fallbackLanguage switch
        {
            SupportedLanguages.PortugueseBrazil => (
                "Convite de Casamento — WedPilot",
                "Este link de convite não está mais ativo. Peça um novo link ao organizador do casamento."),
            SupportedLanguages.Spanish => (
                "Invitación de Boda — WedPilot",
                "Este enlace de invitación ya no está activo. Pide un enlace actualizado al organizador de la boda."),
            _ => (
                "Wedding Invitation — WedPilot",
                "This invite link is no longer active. Ask the wedding owner for an updated link.")
        };

        return BuildHtmlDocument(
            fallbackLanguage,
            fallbackTitle,
            fallbackDescription,
            $"{frontendUrl}/join",
            frontendUrl,
            includeNoIndex: true);
    }

    /// <summary>
    /// Builds a privacy-safe Open Graph HTML document for an email-locked <c>/invite?token=...</c> link.
    /// Never leaks invitee email, assigned role, inviter name, wedding details, or the raw token.
    /// </summary>
    public async Task<string> BuildInvitePreviewAsync(
        string? token,
        string? explicitLang,
        string? acceptLanguageHeader)
    {
        string? existingInviteeLang = null;
        string? weddingDefaultLang = null;
        string? inviterLang = null;

        if (!string.IsNullOrWhiteSpace(token))
        {
            var tokenHash = TokenSecurityHelper.ComputeSha256Hex(token.Trim());
            var invitation = await _invitationRepository.GetByTokenHashAsync(tokenHash);
            if (invitation is not null)
            {
                var existingInvitee = await _userRepository.GetByEmailAsync(invitation.Email);
                existingInviteeLang = existingInvitee?.PreferredLanguage;
                weddingDefaultLang = invitation.Wedding?.DefaultLanguage;
                inviterLang = invitation.InvitedByUser?.PreferredLanguage;
            }
        }

        var language = ResolveLanguage(
            explicitLang,
            existingInviteeLang,
            weddingDefaultLang,
            inviterLang,
            ParseAcceptLanguage(acceptLanguageHeader));

        var (title, description) = language switch
        {
            SupportedLanguages.PortugueseBrazil => (
                "Você foi convidado(a) para colaborar no WedPilot",
                "Abra seu link pessoal de convite para acessar o espaço de planejamento do casamento."),
            SupportedLanguages.Spanish => (
                "Tienes una invitación para colaborar en WedPilot",
                "Abre tu enlace personal de invitación para unirte al espacio de planificación de la boda."),
            _ => (
                "You're invited to collaborate on WedPilot",
                "Open your personal invitation link to join your wedding planning workspace.")
        };

        var frontendUrl = _appSettings.GetNormalizedFrontendUrl();
        return BuildHtmlDocument(
            language,
            title,
            description,
            $"{frontendUrl}/invite",
            frontendUrl,
            includeNoIndex: true);
    }

    /// <summary>
    /// Builds a privacy-safe, localized Open Graph HTML document for a personal <c>/confirm/:code</c> link.
    /// Never leaks group name, contact name, guest names, phone, email, or attendance statuses.
    /// </summary>
    public async Task<string> BuildConfirmPreviewAsync(
        string? code,
        string? explicitLang,
        string? acceptLanguageHeader)
    {
        var frontendUrl = _appSettings.GetNormalizedFrontendUrl();
        var acceptLang = ParseAcceptLanguage(acceptLanguageHeader);

        if (!string.IsNullOrWhiteSpace(code))
        {
            var trimmedCode = code.Trim();
            var group = await _guestGroupRepository.GetByConfirmCodeAsync(trimmedCode);
            if (group?.Wedding is not null)
            {
                var language = ResolveLanguage(explicitLang, group.Wedding.DefaultLanguage, acceptLang);
                var (title, description) = language switch
                {
                    SupportedLanguages.PortugueseBrazil => (
                        $"Confirmar presença — {group.Wedding.Name}",
                        "Abra seu link pessoal para confirmar quem poderá comparecer."),
                    SupportedLanguages.Spanish => (
                        $"Confirmar asistencia — {group.Wedding.Name}",
                        "Abre tu enlace personal para confirmar quién asistirá."),
                    _ => (
                        $"Confirm attendance — {group.Wedding.Name}",
                        "Open your personal link to confirm who is attending.")
                };

                var pageUrl = $"{frontendUrl}/confirm/{Uri.EscapeDataString(trimmedCode)}";
                return BuildHtmlDocument(language, title, description, pageUrl, frontendUrl, includeNoIndex: true);
            }
        }

        var fallbackLanguage = ResolveLanguage(explicitLang, acceptLang);
        var (fallbackTitle, fallbackDescription) = fallbackLanguage switch
        {
            SupportedLanguages.PortugueseBrazil => (
                "Convite de Casamento — WedPilot",
                "Abra seu link pessoal para confirmar sua presença."),
            SupportedLanguages.Spanish => (
                "Invitación de Boda — WedPilot",
                "Abre tu enlace personal para confirmar tu asistencia."),
            _ => (
                "Wedding Invitation — WedPilot",
                "Open your personal link to confirm your attendance.")
        };

        return BuildHtmlDocument(
            fallbackLanguage,
            fallbackTitle,
            fallbackDescription,
            $"{frontendUrl}/",
            frontendUrl,
            includeNoIndex: true);
    }

    /// <summary>
    /// Builds a localized Open Graph HTML document for the root (<c>/</c>) landing page.
    /// </summary>
    public string BuildHomePreview(string? explicitLang, string? acceptLanguageHeader)
    {
        var language = ResolveLanguage(explicitLang, ParseAcceptLanguage(acceptLanguageHeader));
        var (title, description) = language switch
        {
            SupportedLanguages.PortugueseBrazil => (
                "WedPilot — Planejamento de Casamento",
                "Organize tarefas, fornecedores, orçamento e momentos especiais juntos em um só espaço."),
            SupportedLanguages.Spanish => (
                "WedPilot — Planificación de Bodas",
                "Organiza tareas, proveedores, presupuesto y momentos especiales juntos en un solo espacio."),
            _ => (
                "WedPilot — Wedding Planning",
                "Plan tasks, vendors, budget, and shared moments together in one calm workspace.")
        };

        var frontendUrl = _appSettings.GetNormalizedFrontendUrl();
        return BuildHtmlDocument(
            language,
            title,
            description,
            $"{frontendUrl}/",
            frontendUrl,
            includeNoIndex: false);
    }

    private static string ResolveLanguage(string? explicitLang, params string?[] fallbacks)
    {
        var normalizedExplicit = SupportedLanguages.TryNormalize(explicitLang);
        if (normalizedExplicit is not null)
        {
            return normalizedExplicit;
        }

        foreach (var fallback in fallbacks)
        {
            var normalized = SupportedLanguages.TryNormalize(fallback);
            if (normalized is not null)
            {
                return normalized;
            }
        }

        return SupportedLanguages.Default;
    }

    private static string? ParseAcceptLanguage(string? header)
    {
        if (string.IsNullOrWhiteSpace(header))
        {
            return null;
        }

        var candidates = new List<(string Tag, double Quality, int Index)>();
        var parts = header.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        for (var i = 0; i < parts.Length; i++)
        {
            var segments = parts[i].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (segments.Length == 0)
            {
                continue;
            }

            var tag = segments[0];
            var quality = 1.0;

            for (var j = 1; j < segments.Length; j++)
            {
                if (segments[j].StartsWith("q=", StringComparison.OrdinalIgnoreCase) &&
                    double.TryParse(
                        segments[j].AsSpan(2),
                        NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture,
                        out var parsedQ))
                {
                    quality = parsedQ;
                    break;
                }
            }

            if (quality > 0)
            {
                candidates.Add((tag, quality, i));
            }
        }

        foreach (var candidate in candidates.OrderByDescending(c => c.Quality).ThenBy(c => c.Index))
        {
            var normalized = SupportedLanguages.TryNormalize(candidate.Tag);
            if (normalized is not null)
            {
                return normalized;
            }
        }

        return null;
    }

    private static string GetOgLocale(string language) => language switch
    {
        SupportedLanguages.PortugueseBrazil => "pt_BR",
        SupportedLanguages.Spanish => "es_ES",
        _ => "en_US"
    };

    private static string BuildHtmlDocument(
        string language,
        string title,
        string description,
        string pageUrl,
        string frontendUrl,
        bool includeNoIndex)
    {
        var encodedLang = WebUtility.HtmlEncode(language);
        var encodedTitle = WebUtility.HtmlEncode(title);
        var encodedDescription = WebUtility.HtmlEncode(description);
        var encodedUrl = WebUtility.HtmlEncode(pageUrl);
        var encodedImageUrl = WebUtility.HtmlEncode($"{frontendUrl}/images/og-preview.jpg");
        var primaryLocale = GetOgLocale(language);

        var sb = new StringBuilder(1024);
        sb.AppendLine("<!doctype html>");
        sb.Append("<html lang=\"").Append(encodedLang).AppendLine("\">");
        sb.AppendLine("<head>");
        sb.AppendLine("  <meta charset=\"utf-8\">");
        sb.Append("  <title>").Append(encodedTitle).AppendLine("</title>");
        sb.Append("  <meta name=\"description\" content=\"").Append(encodedDescription).AppendLine("\">");
        sb.AppendLine("  <meta name=\"theme-color\" content=\"#F8F6F2\">");
        if (includeNoIndex)
        {
            sb.AppendLine("  <meta name=\"robots\" content=\"noindex, nofollow\">");
        }
        sb.AppendLine("  <meta property=\"og:type\" content=\"website\">");
        sb.AppendLine("  <meta property=\"og:site_name\" content=\"WedPilot\">");
        sb.Append("  <meta property=\"og:locale\" content=\"").Append(primaryLocale).AppendLine("\">");
        foreach (var supported in SupportedLanguages.All)
        {
            if (supported == language)
            {
                continue;
            }
            sb.Append("  <meta property=\"og:locale:alternate\" content=\"").Append(GetOgLocale(supported)).AppendLine("\">");
        }
        sb.Append("  <meta property=\"og:title\" content=\"").Append(encodedTitle).AppendLine("\">");
        sb.Append("  <meta property=\"og:description\" content=\"").Append(encodedDescription).AppendLine("\">");
        sb.Append("  <meta property=\"og:url\" content=\"").Append(encodedUrl).AppendLine("\">");
        sb.Append("  <meta property=\"og:image\" content=\"").Append(encodedImageUrl).AppendLine("\">");
        sb.AppendLine("  <meta property=\"og:image:type\" content=\"image/jpeg\">");
        sb.Append("  <meta property=\"og:image:width\" content=\"").Append(OgImageWidth).AppendLine("\">");
        sb.Append("  <meta property=\"og:image:height\" content=\"").Append(OgImageHeight).AppendLine("\">");
        sb.AppendLine("  <meta property=\"og:image:alt\" content=\"WedPilot\">");
        sb.AppendLine("  <meta name=\"twitter:card\" content=\"summary_large_image\">");
        sb.Append("  <meta name=\"twitter:title\" content=\"").Append(encodedTitle).AppendLine("\">");
        sb.Append("  <meta name=\"twitter:description\" content=\"").Append(encodedDescription).AppendLine("\">");
        sb.Append("  <meta name=\"twitter:image\" content=\"").Append(encodedImageUrl).AppendLine("\">");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.Append("  <h1>").Append(encodedTitle).AppendLine("</h1>");
        sb.Append("  <p>").Append(encodedDescription).AppendLine("</p>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");

        return sb.ToString();
    }
}
