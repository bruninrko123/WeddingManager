using System.Collections.Concurrent;
using System.Reflection;
using WeddingManager.Application.Interfaces;

namespace WeddingManager.Infraestructure.Email;

/// <summary>
/// Loads and caches email template files embedded in the Infrastructure assembly.
/// </summary>
public sealed class EmbeddedEmailTemplateLoader : IEmailTemplateLoader
{
    private const string ResourcePrefix = "WeddingManager.Infraestructure.Email.Templates.";
    private static readonly Assembly TemplateAssembly = typeof(EmbeddedEmailTemplateLoader).Assembly;
    private readonly ConcurrentDictionary<string, string> _cache = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public async Task<string> LoadAsync(string fileName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentException("Template file name is required.", nameof(fileName));
        }

        if (_cache.TryGetValue(fileName, out var cached))
        {
            return cached;
        }

        var resourceName = $"{ResourcePrefix}{fileName}";
        await using var stream = TemplateAssembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException(
                $"Embedded email template '{resourceName}' was not found.",
                resourceName);

        using var reader = new StreamReader(stream);
        var content = await reader.ReadToEndAsync(cancellationToken);
        _cache.TryAdd(fileName, content);
        return content;
    }
}
