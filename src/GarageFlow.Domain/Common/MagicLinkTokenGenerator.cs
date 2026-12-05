using System.Security.Cryptography;
using System.Text;

namespace GarageFlow.Domain.Common;

/// <summary>
/// Generates 256-bit Base64Url Magic Link tokens and computes 64-char SHA-256 hex hashes (.NET 8 compatible, AI-RULE-08).
/// </summary>
public static class MagicLinkTokenGenerator
{
    public static (string RawToken, string TokenHash) Generate()
    {
        byte[] randomBytes = RandomNumberGenerator.GetBytes(32);
        string rawToken = Convert.ToBase64String(randomBytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        string tokenHash = ComputeSha256Hex(rawToken);
        return (rawToken, tokenHash);
    }

    public static string ComputeSha256Hex(string rawToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            throw new DomainException(ErrorCodes.ValidationError, "Token không được để trống.", 400);
        }

        byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim()));
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }
}
