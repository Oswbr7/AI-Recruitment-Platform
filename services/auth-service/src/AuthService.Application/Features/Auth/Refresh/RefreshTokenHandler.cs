using AuthService.Application.Abstractions.Authentication;
using AuthService.Application.Abstractions.Persistence;
using AuthService.Application.Common.Errors;
using AuthService.Application.Common.Security;
using AuthService.Application.Features.Auth.Commands;
using AuthService.Application.Features.Auth.Login;
using AuthService.Domain.Entities;
using BuildingBlocks.Application.Common.Errors;
using MediatR;

namespace AuthService.Application.Features.Auth.Refresh;

public sealed class RefreshTokenHandler
    : IRequestHandler<RefreshTokenCommand, LoginResponse>
{
    private readonly IUserRepository _users;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IJwtProvider _jwt;
    private readonly IUnitOfWork _unitOfWork;

    public RefreshTokenHandler(
        IUserRepository users,
        IRefreshTokenRepository refreshTokens,
        IJwtProvider jwt,
        IUnitOfWork unitOfWork)
    {
        _users = users;
        _refreshTokens = refreshTokens;
        _jwt = jwt;
        _unitOfWork = unitOfWork;
    }

    public async Task<LoginResponse> Handle(
        RefreshTokenCommand request,
        CancellationToken cancellationToken)
    {
        var hash = RefreshTokenFactory.Hash(request.RefreshToken);

        var stored = await _refreshTokens.GetByTokenHashAsync(hash, cancellationToken);

        if (stored is null || !stored.IsActive(DateTime.UtcNow))
            throw new DomainException(UserErrors.InvalidRefreshToken);

        var user = await _users.GetByIdAsync(stored.UserId);

        if (user is null)
            throw new DomainException(UserErrors.InvalidRefreshToken);

        // Rotación: el token usado queda revocado y reemplazado por el nuevo.
        var newRefreshToken = RefreshTokenFactory.NewToken();
        var newHash = RefreshTokenFactory.Hash(newRefreshToken);

        stored.Revoke(newHash);
        await _refreshTokens.UpdateAsync(stored, cancellationToken);

        await _refreshTokens.AddAsync(
            RefreshToken.Create(user.Id, newHash, RefreshTokenFactory.Lifetime),
            cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var token = _jwt.Generate(user);

        return new LoginResponse(
            token.AccessToken,
            token.ExpiresAt,
            new UserSummary(
                user.Id,
                $"{user.FirstName} {user.LastName}".Trim(),
                user.Email,
                user.Role.ToString()),
            newRefreshToken);
    }
}

public sealed class LogoutHandler
    : IRequestHandler<LogoutCommand, Unit>
{
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IUnitOfWork _unitOfWork;

    public LogoutHandler(
        IRefreshTokenRepository refreshTokens,
        IUnitOfWork unitOfWork)
    {
        _refreshTokens = refreshTokens;
        _unitOfWork = unitOfWork;
    }

    public async Task<Unit> Handle(
        LogoutCommand request,
        CancellationToken cancellationToken)
    {
        // Idempotente: revocar un token inexistente no es error.
        var stored = await _refreshTokens.GetByTokenHashAsync(
            RefreshTokenFactory.Hash(request.RefreshToken),
            cancellationToken);

        if (stored is not null && stored.RevokedAt is null)
        {
            stored.Revoke();
            await _refreshTokens.UpdateAsync(stored, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Unit.Value;
    }
}
