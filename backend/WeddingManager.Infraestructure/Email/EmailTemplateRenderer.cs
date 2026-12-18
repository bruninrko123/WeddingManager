using System.Net;
using System.Text.RegularExpressions;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Interfaces;

namespace WeddingManager.Infraestructure.Email;

/// <summary>
/// Renders HTML (wrapped in <c>_layout.html</c>) and plain-text email bodies from template files.
/// </summary>
public sealed partial class EmailTemplateRenderer : IEmailTemplateRenderer
{
    private const string LayoutFileName = "_layout.html";
    private readonly IEmailTemplateLoader _templateLoader;

    public EmailTemplateRenderer(IEmailTemplateLoader templateLoader)
    {
        _templateLoader = templateLoader;
    }

    /// <inheritdoc />
    public async Task<RenderedEmailDto> RenderAsync(
        IEmailTemplate template,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(template);

        var layoutTask = _templateLoader.LoadAsync(LayoutFileName, cancellationToken);
        var htmlTask = _templateLoader.LoadAsync($"{template.TemplateName}.html", cancellationToken);
        var textTask = _templateLoader.LoadAsync($"{template.TemplateName}.txt", cancellationToken);

        await Task.WhenAll(layoutTask, htmlTask, textTask);

        var tokens = template.GetTokens();
        var renderedBody = ReplaceTokens(htmlTask.Result, tokens, htmlEncodeValues: true);
        var fullHtml = ReplaceTokens(
            layoutTask.Result,
            new Dictionary<string, string>
            {
                ["Title"] = WebUtility.HtmlEncode(template.Subject),
                ["Body"] = renderedBody
            },
            htmlEncodeValues: false);

        var plainText = ReplaceTokens(textTask.Result, tokens, htmlEncodeValues: false);

        return new RenderedEmailDto(template.Subject, fullHtml, plainText);
    }

    private static string ReplaceTokens(
        string templateContent,
        IReadOnlyDictionary<string, string> tokens,
        bool htmlEncodeValues)
    {
        return TokenPattern().Replace(templateContent, match =>
        {
            var key = match.Groups[1].Value;
            if (!tokens.TryGetValue(key, out var value))
            {
                return match.Value;
            }

            return htmlEncodeValues ? WebUtility.HtmlEncode(value) : value;
        });
    }

    [GeneratedRegex(@"\{\{(\w+)\}\}", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();
}
