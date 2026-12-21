using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Constants;

namespace WeddingManager.Application.Email;

/// <summary>
/// Template descriptor for password reset emails.
/// </summary>
public sealed record PasswordResetEmailTemplate(
    string Name,
    string ResetUrl,
    int ExpirationMinutes = 30,
    string Language = SupportedLanguages.Default) : IEmailTemplate
{
    public string TemplateName => "password-reset";

    public string Subject => SupportedLanguages.NormalizeOrDefault(Language) switch
    {
        SupportedLanguages.PortugueseBrazil => "Redefina sua senha do WedPilot",
        SupportedLanguages.Spanish => "Restablece tu contraseña de WedPilot",
        _ => "Reset your WedPilot password"
    };

    public IReadOnlyDictionary<string, string> GetTokens() => new Dictionary<string, string>
    {
        ["Name"] = Name,
        ["ResetUrl"] = ResetUrl,
        ["ExpirationMinutes"] = ExpirationMinutes.ToString()
    };
}
