namespace AuthService.Domain.Entities;

/// <summary>
/// Refresh token opaco (C2 auth): el access token vive 1h y se renueva con
/// este token de larga vida (7 días) via POST /api/auth/refresh. Se guarda
/// SOLO el hash SHA-256 del token (nunca el valor en claro); la rotación
/// revoca el anterior y registra qué token lo reemplazó (detección de reuso).
/// </summary>
public class RefreshToken
{
    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTime ExpiresAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? RevokedAt { get; private set; }

    public string? ReplacedByTokenHash { get; private set; }

    private RefreshToken() { }

    private RefreshToken(Guid userId, string tokenHash, DateTime expiresAt)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        TokenHash = tokenHash;
        ExpiresAt = expiresAt;
        CreatedAt = DateTime.UtcNow;
    }

    public static RefreshToken Create(Guid userId, string tokenHash, TimeSpan lifetime)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId is required.", nameof(userId));

        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new ArgumentException("TokenHash is required.", nameof(tokenHash));

        return new RefreshToken(userId, tokenHash, DateTime.UtcNow.Add(lifetime));
    }

    public bool IsActive(DateTime utcNow) =>
        RevokedAt is null && ExpiresAt > utcNow;

    /// <summary>Revoca el token (logout o rotación).</summary>
    public void Revoke(string? replacedByTokenHash = null)
    {
        if (RevokedAt is not null)
            return; // idempotente

        RevokedAt = DateTime.UtcNow;
        ReplacedByTokenHash = replacedByTokenHash;
    }
}
