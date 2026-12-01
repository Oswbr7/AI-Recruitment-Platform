using AuthService.Application.Abstractions.Authentication;
using AuthService.Application.Abstractions.Persistence;
using AuthService.Application.Abstractions.Security;
using AuthService.Application.Common.Errors;
using AuthService.Application.Common.Security;
using AuthService.Application.Features.Auth.Commands;
using AuthService.Domain.Entities;
using BuildingBlocks.Application.Common.Errors;
using MediatR;

namespace AuthService.Application.Features.Auth.Login;

public class LoginHandler
    : IRequestHandler<LoginCommand, LoginResponse>
{
    private readonly IUserRepository _users;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IPasswordHasher _hasher;
    private readonly IJwtProvider _jwt;
    private readonly IUnitOfWork _unitOfWork;

    public LoginHandler(
        IUserRepository users,
        IRefreshTokenRepository refreshTokens,
        IPasswordHasher hasher,
        IJwtProvider jwt,
        IUnitOfWork unitOfWork)
    {
        _users = users;
        _refreshTokens = refreshTokens;
        _hasher = hasher;
        _jwt = jwt;
        _unitOfWork = unitOfWork;
    }

    public async Task<LoginResponse> Handle(
        LoginCommand request,
        CancellationToken cancellationToken)
    {
        var user = await _users.GetByEmailAsync(request.Email);

        if (user is null)
            throw new DomainException(UserErrors.InvalidCredentials);

        if (!_hasher.Verify(request.Password, user.PasswordHash))
            throw new DomainException(UserErrors.InvalidCredentials);

        var token = _jwt.Generate(user);

        // Refresh token opaco: al cliente va el valor, a la base el hash.
        var refreshToken = RefreshTokenFactory.NewToken();
        await _refreshTokens.AddAsync(
            RefreshToken.Create(user.Id, RefreshTokenFactory.Hash(refreshToken), RefreshTokenFactory.Lifetime),
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new LoginResponse(
            token.AccessToken,
            token.ExpiresAt,
            new UserSummary(
                user.Id,
                $"{user.FirstName} {user.LastName}".Trim(),
                user.Email,
                user.Role.ToString()),
            refreshToken);
    }
}
