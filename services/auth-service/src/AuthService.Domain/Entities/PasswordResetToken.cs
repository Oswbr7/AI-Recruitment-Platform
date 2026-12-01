namespace AuthService.Domain.Entities;

/// <summary>
/// Token de restablecimiento de contraseña (C3 auth): opaco, de un solo
/// uso y corta vida (1h). En la base solo el hash SHA-256. La entrega del
/// token por email es trabajo futuro (servicio de email); en Development el
/// endpoint forgot-password lo devuelve en la respuesta (dev-mode
/// documentado).
/// </summary>
public class PasswordResetToken
{
    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTime ExpiresAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? UsedAt { get; private set; }

    private PasswordResetToken() { }

    private PasswordResetToken(Guid userId, string tokenHash, DateTime expiresAt)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        TokenHash = tokenHash;
        ExpiresAt = expiresAt;
        CreatedAt = DateTime.UtcNow;
    }

    public static PasswordResetToken Create(Guid userId, string tokenHash, TimeSpan lifetime)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId is required.", nameof(userId));

        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new ArgumentException("TokenHash is required.", nameof(tokenHash));

        return new PasswordResetToken(userId, tokenHash, DateTime.UtcNow.Add(lifetime));
    }

    public bool IsActive(DateTime utcNow) =>
        UsedAt is null && ExpiresAt > utcNow;

    /// <summary>Marca el token como usado (un solo uso).</summary>
    public void MarkUsed()
    {
        UsedAt ??= DateTime.UtcNow;
    }
}
