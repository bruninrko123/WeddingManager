using WeddingManager.Application.DTOs;

namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Renders an <see cref="IEmailTemplate"/> into HTML and plain-text email bodies.
/// </summary>
public interface IEmailTemplateRenderer
{
    Task<RenderedEmailDto> RenderAsync(IEmailTemplate template, CancellationToken cancellationToken = default);
}
