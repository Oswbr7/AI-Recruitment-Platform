using AuthService.Domain.Entities;

namespace AuthService.Application.Abstractions.Persistence;

public interface IPasswordResetTokenRepository
{
    Task AddAsync(PasswordResetToken resetToken, CancellationToken cancellationToken);

    Task<PasswordResetToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);

    Task UpdateAsync(PasswordResetToken resetToken, CancellationToken cancellationToken);
}
