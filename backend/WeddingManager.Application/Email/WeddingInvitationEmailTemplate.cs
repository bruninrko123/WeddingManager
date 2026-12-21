using WeddingManager.Application.Interfaces;
using WeddingManager.Domain.Constants;
using WeddingManager.Domain.Enums;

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
    int ExpirationDays = 7,
    string Language = SupportedLanguages.Default) : IEmailTemplate
{
    public string TemplateName => "wedding-invitation";

    public string Subject => SupportedLanguages.NormalizeOrDefault(Language) switch
    {
        SupportedLanguages.PortugueseBrazil => $"Você foi convidado(a) para planejar {WeddingName} no WedPilot",
        SupportedLanguages.Spanish => $"Te invitaron a planificar {WeddingName} en WedPilot",
        _ => $"You're invited to plan {WeddingName} on WedPilot"
    };

    public static string GetLocalizedRoleName(WeddingRole role, string? language)
    {
        return SupportedLanguages.NormalizeOrDefault(language) switch
        {
            SupportedLanguages.PortugueseBrazil => role switch
            {
                WeddingRole.Owner => "Proprietário",
                WeddingRole.Partner => "Parceiro(a)",
                WeddingRole.Planner => "Organizador(a)",
                _ => "Membro"
            },
            SupportedLanguages.Spanish => role switch
            {
                WeddingRole.Owner => "Propietario",
                WeddingRole.Partner => "Pareja",
                WeddingRole.Planner => "Organizador",
                _ => "Miembro"
            },
            _ => role.ToString()
        };
    }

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
