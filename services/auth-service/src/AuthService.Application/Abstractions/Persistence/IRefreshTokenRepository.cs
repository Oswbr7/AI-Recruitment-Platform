using AuthService.Domain.Entities;

namespace AuthService.Application.Abstractions.Persistence;

public interface IRefreshTokenRepository
{
    Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken);

    Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>
    /// Tokens activos (no revocados, no expirados) de un usuario. Se usa al
    /// cambiar la contraseña: revoca TODAS las sesiones — una credencial
    /// comprometida no puede seguir renovando access tokens.
    /// </summary>
    Task<IReadOnlyList<RefreshToken>> GetActiveByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    Task UpdateAsync(RefreshToken refreshToken, CancellationToken cancellationToken);
}
