using WeddingManager.Application.Interfaces;

namespace WeddingManager.Application.Email;

/// <summary>
/// Template descriptor for email-locked wedding invitation emails.
/// </summary>
public sealed record WeddingInvitationEmailTemplate(
    string InviterName,
    string WeddingName,
    string RoleName,
    string RecipientEmail,
    string InviteUrl,
    int ExpirationDays = 7) : IEmailTemplate
{
    public string TemplateName => "wedding-invitation";

    public string Subject => $"You're invited to plan {WeddingName} on WedPilot";

    public IReadOnlyDictionary<string, string> GetTokens() => new Dictionary<string, string>
    {
        ["InviterName"] = InviterName,
        ["WeddingName"] = WeddingName,
        ["RoleName"] = RoleName,
        ["RecipientEmail"] = RecipientEmail,
        ["InviteUrl"] = InviteUrl,
        ["ExpirationDays"] = ExpirationDays.ToString()
    };
}
