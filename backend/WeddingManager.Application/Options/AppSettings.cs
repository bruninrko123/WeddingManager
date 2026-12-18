namespace WeddingManager.Application.Options;

/// <summary>
/// Application-level URL configuration bound from the <c>App</c> section.
/// </summary>
public class AppSettings
{
    public string FrontendUrl { get; set; } = "http://localhost:4200";

    /// <summary>
    /// Returns the configured frontend base URL without a trailing slash.
    /// </summary>
    public string GetNormalizedFrontendUrl() =>
        string.IsNullOrWhiteSpace(FrontendUrl)
            ? "http://localhost:4200"
            : FrontendUrl.Trim().TrimEnd('/');
}
