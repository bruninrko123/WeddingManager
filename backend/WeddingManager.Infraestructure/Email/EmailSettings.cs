namespace WeddingManager.Infraestructure.Email;

/// <summary>
/// Transactional email settings bound from the <c>Email</c> configuration section.
/// </summary>
public class EmailSettings
{
    public string Provider { get; set; } = "Console";
    public string FromAddress { get; set; } = "noreply.wedpilot@gmail.com";
    public string FromName { get; set; } = "WedPilot";
    public string SmtpHost { get; set; } = "smtp.gmail.com";
    public int SmtpPort { get; set; } = 587;
    public string SmtpUsername { get; set; } = string.Empty;
    public string SmtpPassword { get; set; } = string.Empty;
}
