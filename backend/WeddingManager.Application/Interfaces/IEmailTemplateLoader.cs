namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Loads raw email template source content by file name.
/// </summary>
public interface IEmailTemplateLoader
{
    Task<string> LoadAsync(string fileName, CancellationToken cancellationToken = default);
}
