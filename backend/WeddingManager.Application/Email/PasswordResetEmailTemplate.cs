using WeddingManager.Application.Interfaces;

namespace WeddingManager.Application.Email;

/// <summary>
/// Template descriptor for password reset emails.
/// </summary>
public sealed record PasswordResetEmailTemplate(
    string Name,
    string ResetUrl,
    int ExpirationMinutes = 30) : IEmailTemplate
{
    public string TemplateName => "password-reset";

    public string Subject => "Reset your WedPilot password";

    public IReadOnlyDictionary<string, string> GetTokens() => new Dictionary<string, string>
    {
        ["Name"] = Name,
        ["ResetUrl"] = ResetUrl,
        ["ExpirationMinutes"] = ExpirationMinutes.ToString()
    };
}
