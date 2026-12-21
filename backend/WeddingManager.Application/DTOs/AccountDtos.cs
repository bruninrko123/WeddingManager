namespace WeddingManager.Application.DTOs;

public class UpdateProfileDto
{
    public string Name { get; set; } = string.Empty;
    public string? Bio { get; set; }
}

public class UpdateEmailDto
{
    public string NewEmail { get; set; } = string.Empty;
    public string CurrentPassword { get; set; } = string.Empty;
}

public class ChangePasswordDto
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

public class UpdateLanguageDto
{
    public string PreferredLanguage { get; set; } = string.Empty;
}
