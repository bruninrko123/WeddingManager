namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Sends transactional HTML and plain-text emails.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string plainTextBody,
        CancellationToken cancellationToken = default);
}
