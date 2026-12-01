using AuthService.Application.Abstractions.Authentication;
using AuthService.Application.Abstractions.Persistence;
using AuthService.Application.Common.Errors;
using AuthService.Application.Common.Security;
using AuthService.Application.Features.Auth.Commands;
using AuthService.Application.Features.Auth.Refresh;
using AuthService.Domain.Entities;
using AuthService.Domain.Enums;
using BuildingBlocks.Application.Common.Errors;
using Moq;

namespace AuthService.Tests.Features.Auth.Refresh;

public class RefreshTokenHandlerTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IRefreshTokenRepository> _refreshTokens = new();
    private readonly Mock<IJwtProvider> _jwt = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private RefreshTokenHandler CreateHandler() =>
        new(_users.Object, _refreshTokens.Object, _jwt.Object, _unitOfWork.Object);

    private static User ExistingUser() =>
        new()
        {
            Id = Guid.NewGuid(),
            Email = "juan@example.com",
            FirstName = "Juan",
            LastName = "Pérez",
            Role = UserRole.Candidate,
        };

    [Fact]
    public async Task Handle_UnknownToken_Throws401()
    {
        _refreshTokens.Setup(x => x.GetByTokenHashAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((RefreshToken?)null);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            CreateHandler().Handle(new RefreshTokenCommand("token-falso"), CancellationToken.None));

        Assert.Equal(UserErrors.InvalidRefreshToken, ex.Error);
    }

    [Fact]
    public async Task Handle_ExpiredToken_Throws401()
    {
        var stored = RefreshToken.Create(Guid.NewGuid(), "hash", TimeSpan.FromDays(-1)); // ya expiró
        _refreshTokens.Setup(x => x.GetByTokenHashAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(stored);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            CreateHandler().Handle(new RefreshTokenCommand("cualquiera"), CancellationToken.None));

        Assert.Equal(UserErrors.InvalidRefreshToken, ex.Error);
    }

    [Fact]
    public async Task Handle_RevokedToken_Throws401()
    {
        var stored = RefreshToken.Create(Guid.NewGuid(), "hash", RefreshTokenFactory.Lifetime);
        stored.Revoke();
        _refreshTokens.Setup(x => x.GetByTokenHashAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(stored);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            CreateHandler().Handle(new RefreshTokenCommand("cualquiera"), CancellationToken.None));

        Assert.Equal(UserErrors.InvalidRefreshToken, ex.Error);
    }

    [Fact]
    public async Task Handle_ValidToken_RotatesAndReturnsNewTokens()
    {
        var user = ExistingUser();
        var opaque = "token-opaco-valido";
        var stored = RefreshToken.Create(user.Id, RefreshTokenFactory.Hash(opaque), RefreshTokenFactory.Lifetime);

        _refreshTokens.Setup(x => x.GetByTokenHashAsync(
                RefreshTokenFactory.Hash(opaque), It.IsAny<CancellationToken>()))
            .ReturnsAsync(stored);
        _users.Setup(x => x.GetByIdAsync(user.Id)).ReturnsAsync(user);
        _jwt.Setup(x => x.Generate(user))
            .Returns(new GeneratedToken("nuevo-access", DateTime.UtcNow.AddHours(1)));

        var result = await CreateHandler().Handle(
            new RefreshTokenCommand(opaque), CancellationToken.None);

        // Nuevo access token y NUEVO refresh token (rotación).
        Assert.Equal("nuevo-access", result.AccessToken);
        Assert.False(string.IsNullOrWhiteSpace(result.RefreshToken));
        Assert.NotEqual(opaque, result.RefreshToken);

        // El token usado quedó revocado y reemplazado.
        Assert.NotNull(stored.RevokedAt);
        Assert.NotNull(stored.ReplacedByTokenHash);

        _refreshTokens.Verify(
            x => x.AddAsync(
                It.Is<RefreshToken>(t => t.UserId == user.Id && t.TokenHash == stored.ReplacedByTokenHash),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_RotatedTokenCannotBeReused()
    {
        // Tras la rotación, el MISMO token vuelve a llegar: está revocado → 401.
        var user = ExistingUser();
        var opaque = "token-reusado";
        var stored = RefreshToken.Create(user.Id, RefreshTokenFactory.Hash(opaque), RefreshTokenFactory.Lifetime);
        stored.Revoke("hash-del-reemplazo");

        _refreshTokens.Setup(x => x.GetByTokenHashAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(stored);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            CreateHandler().Handle(new RefreshTokenCommand(opaque), CancellationToken.None));

        Assert.Equal(UserErrors.InvalidRefreshToken, ex.Error);
    }
}

public class LogoutHandlerTests
{
    private readonly Mock<IRefreshTokenRepository> _refreshTokens = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private LogoutHandler CreateHandler() =>
        new(_refreshTokens.Object, _unitOfWork.Object);

    [Fact]
    public async Task Handle_ActiveToken_RevokesIt()
    {
        var opaque = "token-a-revocar";
        var stored = RefreshToken.Create(Guid.NewGuid(), RefreshTokenFactory.Hash(opaque), RefreshTokenFactory.Lifetime);
        _refreshTokens.Setup(x => x.GetByTokenHashAsync(
                RefreshTokenFactory.Hash(opaque), It.IsAny<CancellationToken>()))
            .ReturnsAsync(stored);

        await CreateHandler().Handle(new LogoutCommand(opaque), CancellationToken.None);

        Assert.NotNull(stored.RevokedAt);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_UnknownToken_IsIdempotent()
    {
        _refreshTokens.Setup(x => x.GetByTokenHashAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((RefreshToken?)null);

        // No lanza: logout es idempotente.
        await CreateHandler().Handle(new LogoutCommand("inexistente"), CancellationToken.None);

        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
