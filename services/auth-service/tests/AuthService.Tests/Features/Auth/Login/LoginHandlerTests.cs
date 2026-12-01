using BuildingBlocks.Application.Common.Errors;
using AuthService.Application.Abstractions.Authentication;
using AuthService.Application.Abstractions.Persistence;
using AuthService.Application.Abstractions.Security;
using AuthService.Application.Common.Errors;
using AuthService.Application.Features.Auth.Commands;
using AuthService.Application.Features.Auth.Login;
using AuthService.Domain.Entities;
using AuthService.Domain.Enums;
using Moq;

namespace AuthService.Tests.Features.Auth.Login;

public class LoginHandlerTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IRefreshTokenRepository> _refreshTokens = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<IJwtProvider> _jwt = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private LoginHandler CreateHandler() =>
        new(_users.Object, _refreshTokens.Object, _hasher.Object, _jwt.Object, _unitOfWork.Object);

    private static User ExistingUser() =>
        new()
        {
            Id = Guid.NewGuid(),
            Email = "juan@example.com",
            PasswordHash = "hash",
            FirstName = "Juan",
            LastName = "Pérez",
            Role = UserRole.Recruiter,
        };

    [Fact]
    public async Task Handle_UserNotFound_ReturnsInvalidCredentials()
    {
        _users.Setup(x => x.GetByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((User?)null);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            CreateHandler().Handle(
                new LoginCommand("noexiste@example.com", "Password123!"),
                CancellationToken.None));

        Assert.Equal(UserErrors.InvalidCredentials, ex.Error);
        _jwt.Verify(x => x.Generate(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WrongPassword_ReturnsInvalidCredentials()
    {
        var user = ExistingUser();
        _users.Setup(x => x.GetByEmailAsync(user.Email)).ReturnsAsync(user);
        _hasher.Setup(x => x.Verify("mala", user.PasswordHash)).Returns(false);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            CreateHandler().Handle(
                new LoginCommand(user.Email, "mala"),
                CancellationToken.None));

        Assert.Equal(UserErrors.InvalidCredentials, ex.Error);
        _jwt.Verify(x => x.Generate(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ValidCredentials_ReturnsLoginResponseWithUserSummary()
    {
        var user = ExistingUser();
        var expiresAt = DateTime.UtcNow.AddHours(8);

        _users.Setup(x => x.GetByEmailAsync(user.Email)).ReturnsAsync(user);
        _hasher.Setup(x => x.Verify("Password123!", user.PasswordHash)).Returns(true);
        _jwt.Setup(x => x.Generate(user))
            .Returns(new GeneratedToken("token-jwt", expiresAt));

        var result = await CreateHandler().Handle(
            new LoginCommand(user.Email, "Password123!"),
            CancellationToken.None);

        // Contrato que el frontend consume (LoginResponse.ts):
        // accessToken, expiresAt y user {id, fullName, email, role}.
        Assert.Equal("token-jwt", result.AccessToken);
        Assert.Equal(expiresAt, result.ExpiresAt);
        Assert.Equal(user.Id, result.User.Id);
        Assert.Equal("Juan Pérez", result.User.FullName);
        Assert.Equal(user.Email, result.User.Email);
        Assert.Equal("Recruiter", result.User.Role);

        // C2 auth: el login también emite un refresh token (al cliente el
        // valor, a la base solo el hash).
        Assert.False(string.IsNullOrWhiteSpace(result.RefreshToken));
        _refreshTokens.Verify(
            x => x.AddAsync(
                It.Is<AuthService.Domain.Entities.RefreshToken>(t => t.UserId == user.Id),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);

        _jwt.Verify(x => x.Generate(user), Times.Once);
    }
}
