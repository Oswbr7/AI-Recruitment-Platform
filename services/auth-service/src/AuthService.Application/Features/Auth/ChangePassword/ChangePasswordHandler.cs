using AuthService.Application.Abstractions.Persistence;
using AuthService.Application.Abstractions.Security;
using AuthService.Application.Common.Errors;
using AuthService.Application.Features.Auth.Commands;
using BuildingBlocks.Application.Common.Errors;
using MediatR;

namespace AuthService.Application.Features.Auth.ChangePassword;

public sealed class ChangePasswordHandler
    : IRequestHandler<ChangePasswordCommand, Unit>
{
    private readonly IUserRepository _users;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IPasswordHasher _hasher;
    private readonly IUnitOfWork _unitOfWork;

    public ChangePasswordHandler(
        IUserRepository users,
        IRefreshTokenRepository refreshTokens,
        IPasswordHasher hasher,
        IUnitOfWork unitOfWork)
    {
        _users = users;
        _refreshTokens = refreshTokens;
        _hasher = hasher;
        _unitOfWork = unitOfWork;
    }

    public async Task<Unit> Handle(
        ChangePasswordCommand request,
        CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(request.UserId);

        if (user is null)
            throw new DomainException(UserErrors.UserNotFound);

        if (!_hasher.Verify(request.CurrentPassword, user.PasswordHash))
            throw new DomainException(UserErrors.InvalidCurrentPassword);

        user.PasswordHash = _hasher.Hash(request.NewPassword);

        // Seguridad: cambiar la contraseña cierra TODAS las sesiones. Un
        // refresh token robado no debe sobrevivir al cambio de credencial.
        // Revoke es idempotente; todo en la misma UoW (atómico).
        var activeTokens = await _refreshTokens.GetActiveByUserIdAsync(
            user.Id,
            cancellationToken);

        foreach (var token in activeTokens)
            token.Revoke();

        await _users.UpdateAsync(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
