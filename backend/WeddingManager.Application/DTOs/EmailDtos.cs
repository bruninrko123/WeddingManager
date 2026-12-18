namespace WeddingManager.Application.DTOs;

/// <summary>
/// Rendered subject, HTML body, and plain-text fallback produced by <see cref="Interfaces.IEmailTemplateRenderer"/>.
/// </summary>
public sealed record RenderedEmailDto(string Subject, string HtmlBody, string PlainTextBody);
