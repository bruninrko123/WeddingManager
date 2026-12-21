namespace WeddingManager.Domain.Constants;

/// <summary>
/// Canonical UI and email language codes supported by WeddingManager.
/// </summary>
public static class SupportedLanguages
{
    public const string English = "en";
    public const string PortugueseBrazil = "pt-BR";
    public const string Spanish = "es";
    public const string Default = English;

    public static readonly IReadOnlyList<string> All =
    [
        English,
        PortugueseBrazil,
        Spanish
    ];

    /// <summary>
    /// Normalizes a raw language tag to a supported canonical code, or returns <c>null</c> when unsupported.
    /// </summary>
    public static string? TryNormalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim().ToLowerInvariant();
        if (normalized == "en" || normalized.StartsWith("en-", StringComparison.Ordinal))
        {
            return English;
        }

        if (normalized == "pt" || normalized == "pt-br")
        {
            return PortugueseBrazil;
        }

        if (normalized == "es" || normalized.StartsWith("es-", StringComparison.Ordinal))
        {
            return Spanish;
        }

        return null;
    }

    /// <summary>
    /// Normalizes a raw language tag, falling back to <see cref="Default"/> when missing or unsupported.
    /// </summary>
    public static string NormalizeOrDefault(string? value) => TryNormalize(value) ?? Default;

    /// <summary>
    /// Returns <c>true</c> if the value maps to a supported canonical language code.
    /// </summary>
    public static bool IsSupported(string? value) => TryNormalize(value) is not null;
}
