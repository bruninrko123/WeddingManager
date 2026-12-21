using WeddingManager.Domain.Constants;

namespace WeddingManager.Domain.Entities
{
    /// <summary>
    /// Registered application user who can belong to one or more weddings.
    /// </summary>
    public class User
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";
        public string PasswordHash { get; set; } = string.Empty;
        public string? Bio { get; set; }
        public string? ProfileImageKey { get; set; }
        public string PreferredLanguage { get; set; } = SupportedLanguages.Default;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<WeddingUser> WeddingUsers { get; set; } = new List<WeddingUser>();

    }
}