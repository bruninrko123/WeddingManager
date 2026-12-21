using WeddingManager.Domain.Constants;

namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Describes a transactional email template and its substitution tokens.
/// </summary>
public interface IEmailTemplate
{
    /// <summary>
    /// Base template file name without extension (resolves <c>{TemplateName}.html</c> and <c>{TemplateName}.txt</c>).
    /// </summary>
    string TemplateName { get; }

    /// <summary>
    /// Canonical language code used to select localized template assets and layout text.
    /// </summary>
    string Language => SupportedLanguages.Default;

    /// <summary>
    /// Email subject line.
    /// </summary>
    string Subject { get; }

    /// <summary>
    /// Placeholder key/value pairs substituted into the HTML and plain-text templates.
    /// </summary>
    IReadOnlyDictionary<string, string> GetTokens();
}
