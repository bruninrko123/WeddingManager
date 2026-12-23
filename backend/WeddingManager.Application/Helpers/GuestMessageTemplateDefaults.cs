using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using WeddingManager.Domain.Constants;

namespace WeddingManager.Application.Helpers;

/// <summary>
/// Built-in token registry, localized default invitation/reminder templates, and slug/phone helpers.
/// Internal <c>{{token}}</c> syntax is never displayed directly to end users.
/// </summary>
public static partial class GuestMessageTemplateDefaults
{
    public const string CustomTokenPrefix = "custom:";

    public static readonly IReadOnlySet<string> BuiltInKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "contact_name",
        "group_name",
        "guest_names",
        "confirm_link",
        "wedding_name",
        "wedding_date",
        "venue",
        "reply_deadline"
    };

    public static string GetDefaultInviteTemplate(string? language) =>
        SupportedLanguages.NormalizeOrDefault(language) switch
        {
            SupportedLanguages.PortugueseBrazil =>
                "Olá {{contact_name}}! Estamos muito felizes em convidar {{guest_names}} para celebrar {{wedding_name}} no dia {{wedding_date}}, em {{venue}}.\n\nPor favor, confirme quem poderá comparecer até {{reply_deadline}} pelo seu link pessoal:\n{{confirm_link}}",
            SupportedLanguages.Spanish =>
                "¡Hola {{contact_name}}! Nos hace mucha ilusión invitar a {{guest_names}} a celebrar {{wedding_name}} el {{wedding_date}} en {{venue}}.\n\nPor favor, confirma quién asistirá antes del {{reply_deadline}} en tu enlace personal:\n{{confirm_link}}",
            _ =>
                "Hi {{contact_name}}! We would love to celebrate {{wedding_name}} with {{guest_names}} on {{wedding_date}} at {{venue}}.\n\nPlease let us know who can make it by {{reply_deadline}} using your personal link:\n{{confirm_link}}"
        };

    public static string GetDefaultReminderTemplate(string? language) =>
        SupportedLanguages.NormalizeOrDefault(language) switch
        {
            SupportedLanguages.PortugueseBrazil =>
                "Oi {{contact_name}}, passando para lembrar com carinho da confirmação de presença para {{wedding_name}} em {{wedding_date}}.\n\nSe puder responder até {{reply_deadline}}, acesse seu link pessoal:\n{{confirm_link}}",
            SupportedLanguages.Spanish =>
                "Hola {{contact_name}}, te recordamos con cariño confirmar tu asistencia para {{wedding_name}} el {{wedding_date}}.\n\nSi puedes responder antes del {{reply_deadline}}, usa tu enlace personal:\n{{confirm_link}}",
            _ =>
                "Hi {{contact_name}}, just a warm reminder to confirm attendance for {{wedding_name}} on {{wedding_date}}.\n\nPlease reply by {{reply_deadline}} using your personal link:\n{{confirm_link}}"
        };

    public static string ResolveDefaultPhoneCountryCode(string? explicitCode, string? defaultLanguage)
    {
        if (!string.IsNullOrWhiteSpace(explicitCode))
        {
            var digits = DigitsOnlyRegex().Replace(explicitCode, "");
            if (digits.Length > 0)
            {
                return digits;
            }
        }

        return SupportedLanguages.NormalizeOrDefault(defaultLanguage) switch
        {
            SupportedLanguages.PortugueseBrazil => "55",
            SupportedLanguages.Spanish => "34",
            _ => "1"
        };
    }

    public static string SlugifyKey(string label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return string.Empty;
        }

        var normalized = label.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch);
            }
        }

        var ascii = sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
        var slug = NonAlphaNumRegex().Replace(ascii, "_").Trim('_');
        if (slug.Length > 48)
        {
            slug = slug[..48].TrimEnd('_');
        }

        return slug;
    }

    public static string? ScrubCustomToken(string? template, string customKey)
    {
        if (string.IsNullOrWhiteSpace(template) || string.IsNullOrWhiteSpace(customKey))
        {
            return template;
        }

        var token = $"{{{{{CustomTokenPrefix}{customKey}}}}}";
        var updated = template.Replace(token, string.Empty, StringComparison.OrdinalIgnoreCase);
        updated = DoubleSpaceRegex().Replace(updated, " ");
        updated = SpaceBeforePunctuationRegex().Replace(updated, "$1");
        return updated.Trim();
    }

    [GeneratedRegex(@"[^\d]")]
    private static partial Regex DigitsOnlyRegex();

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonAlphaNumRegex();

    [GeneratedRegex(@"[ \t]{2,}")]
    private static partial Regex DoubleSpaceRegex();

    [GeneratedRegex(@"[ \t]+([,.;:!?])")]
    private static partial Regex SpaceBeforePunctuationRegex();
}
