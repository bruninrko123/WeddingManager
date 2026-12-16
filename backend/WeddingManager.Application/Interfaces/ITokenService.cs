using WeddingManager.Domain.Entities;

namespace WeddingManager.Application.Interfaces;

public interface ITokenService
{
    string GenerateToken(User user);
}
