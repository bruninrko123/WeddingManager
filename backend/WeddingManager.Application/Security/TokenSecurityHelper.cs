using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace WeddingManager.Application.Security;

/// <summary>
/// Cryptographic helpers for generating URL-safe tokens and computing SHA-256 hex digests.
/// </summary>
public static class TokenSecurityHelper
{
    /// <summary>
    /// Generates a cryptographically random URL-safe token.
    /// </summary>
    public static string GenerateUrlSafeToken(int byteLength = 32)
    {
        var bytes = RandomNumberGenerator.GetBytes(byteLength);
        return Base64Url.EncodeToString(bytes);
    }

    /// <summary>
    /// Computes the 64-character uppercase SHA-256 hexadecimal hash of a raw token.
    /// </summary>
    public static string ComputeSha256Hex(string rawToken)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hash);
    }
}
