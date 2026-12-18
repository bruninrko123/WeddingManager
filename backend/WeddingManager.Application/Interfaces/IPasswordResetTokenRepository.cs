using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Persistence operations for <see cref="PasswordResetToken"/> records.
/// </summary>
public interface IPasswordResetTokenRepository
{
    Task<PasswordResetToken> AddAsync(PasswordResetToken token);
    Task<PasswordResetToken?> GetByTokenHashAsync(string tokenHash);
    Task InvalidateActiveTokensForUserAsync(Guid userId);
    Task SaveChangesAsync();
}
