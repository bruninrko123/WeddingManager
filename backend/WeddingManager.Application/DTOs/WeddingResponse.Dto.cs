using WeddingManager.Domain.Constants;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Application.DTOs
{
    public class WeddingResponseDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public DateOnly WeddingDate { get; set; }
        public string Location { get; set; } = "";
        public string DefaultLanguage { get; set; } = SupportedLanguages.Default;
        public WeddingRole CurrentUserRole { get; set; }
    }
}