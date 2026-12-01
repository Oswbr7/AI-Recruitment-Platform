using AuthService.Domain.Entities;
using AuthService.Application.Abstractions.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Persistence.Repositories;

public class PasswordResetTokenRepository : IPasswordResetTokenRepository
{
    private readonly AppDbContext _context;

    public PasswordResetTokenRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(PasswordResetToken resetToken, CancellationToken cancellationToken)
    {
        await _context.PasswordResetTokens.AddAsync(resetToken, cancellationToken);
    }

    public async Task<PasswordResetToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken)
    {
        return await _context.PasswordResetTokens
            .FirstOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);
    }

    public Task UpdateAsync(PasswordResetToken resetToken, CancellationToken cancellationToken)
    {
        _context.PasswordResetTokens.Update(resetToken);

        return Task.CompletedTask;
    }
}
