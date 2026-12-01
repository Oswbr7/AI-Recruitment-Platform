using System.Security.Cryptography;
using System.Text;

namespace AuthService.Application.Common.Security;

/// <summary>
/// Generación y hashing de refresh tokens opacos (C2 auth). El token en
/// claro viaja SOLO al cliente; en la base se guarda el hash SHA-256.
/// Puro y testeable.
/// </summary>
public static class RefreshTokenFactory
{
    /// <summary>Vida del refresh token (el access token vive 1h).</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    /// <summary>Token opaco de 512 bits en base64 (URL-safe para headers).</summary>
    public static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(64))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

    /// <summary>Hash SHA-256 hex del token (lo que se persiste).</summary>
    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
