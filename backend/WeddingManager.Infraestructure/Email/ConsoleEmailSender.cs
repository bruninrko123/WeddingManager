using Microsoft.Extensions.Logging;
using WeddingManager.Application.Interfaces;

namespace WeddingManager.Infraestructure.Email;

/// <summary>
/// Development fallback email sender that logs message links to the application console.
/// </summary>
public class ConsoleEmailSender : IEmailSender
{
    private readonly ILogger<ConsoleEmailSender> _logger;
    private readonly EmailSettings _settings;

    public ConsoleEmailSender(ILogger<ConsoleEmailSender> logger, EmailSettings settings)
    {
        _logger = logger;
        _settings = settings;
    }

    /// <inheritdoc />
    public Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string plainTextBody,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "ConsoleEmailSender | From: {FromName} <{FromAddress}> | To: {ToEmail} | Subject: {Subject}{NewLine}{PlainTextBody}",
            _settings.FromName,
            _settings.FromAddress,
            toEmail,
            subject,
            Environment.NewLine,
            plainTextBody);

        return Task.CompletedTask;
    }
}
