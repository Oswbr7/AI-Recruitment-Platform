using AuthService.Application.Abstractions.Persistence;
using AuthService.Application.Abstractions.Security;
using AuthService.Application.Common.Errors;
using AuthService.Application.Common.Security;
using AuthService.Application.Features.Auth.Commands;
using AuthService.Application.Features.Auth.ResetPassword;
using AuthService.Domain.Entities;
using BuildingBlocks.Application.Common.Errors;
using Moq;

namespace AuthService.Tests.Features.Auth.ResetPassword;

public class ForgotPasswordHandlerTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IPasswordResetTokenRepository> _resetTokens = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private ForgotPasswordHandler CreateHandler() =>
        new(_users.Object, _resetTokens.Object, _unitOfWork.Object);

    [Fact]
    public async Task Handle_ExistingEmail_CreatesTokenAndReturnsIt()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "juan@example.com" };
        _users.Setup(x => x.GetByEmailAsync("juan@example.com")).ReturnsAsync(user);

        var result = await CreateHandler().Handle(
            new ForgotPasswordCommand("juan@example.com"), CancellationToken.None);

        Assert.False(string.IsNullOrWhiteSpace(result.DevResetToken));

        _resetTokens.Verify(
            x => x.AddAsync(
                It.Is<PasswordResetToken>(t =>
                    t.UserId == user.Id &&
                    t.TokenHash == RefreshTokenFactory.Hash(result.DevResetToken!)),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_UnknownEmail_ReturnsNoToken_AndCreatesNothing()
    {
        // Anti-enumeración: mismo resultado vacío, sin crear nada.
        _users.Setup(x => x.GetByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((User?)null);

        var result = await CreateHandler().Handle(
            new ForgotPasswordCommand("noexiste@example.com"), CancellationToken.None);

        Assert.Null(result.DevResetToken);
        _resetTokens.Verify(
            x => x.AddAsync(It.IsAny<PasswordResetToken>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }
}

public class ResetPasswordHandlerTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IPasswordResetTokenRepository> _resetTokens = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private ResetPasswordHandler CreateHandler() =>
        new(_users.Object, _resetTokens.Object, _hasher.Object, _unitOfWork.Object);

    private static (User User, PasswordResetToken Token, string Opaque) ActiveReset()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "juan@example.com", PasswordHash = "hash-viejo" };
        var opaque = "token-reset-valido";
        var token = PasswordResetToken.Create(
            user.Id, RefreshTokenFactory.Hash(opaque), ForgotPasswordHandler.TokenLifetime);
        return (user, token, opaque);
    }

    [Fact]
    public async Task Handle_ValidToken_ResetsPasswordAndMarksUsed()
    {
        var (user, token, opaque) = ActiveReset();
        _resetTokens.Setup(x => x.GetByTokenHashAsync(
                RefreshTokenFactory.Hash(opaque), It.IsAny<CancellationToken>()))
            .ReturnsAsync(token);
        _users.Setup(x => x.GetByIdAsync(user.Id)).ReturnsAsync(user);
        _hasher.Setup(x => x.Hash("PasswordNueva1!")).Returns("hash-nuevo");

        await CreateHandler().Handle(
            new ResetPasswordCommand(opaque, "PasswordNueva1!"), CancellationToken.None);

        Assert.Equal("hash-nuevo", user.PasswordHash);
        Assert.NotNull(token.UsedAt);

        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_UnknownToken_Throws400()
    {
        _resetTokens.Setup(x => x.GetByTokenHashAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PasswordResetToken?)null);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            CreateHandler().Handle(
                new ResetPasswordCommand("token-falso", "PasswordNueva1!"), CancellationToken.None));

        Assert.Equal(UserErrors.InvalidResetToken, ex.Error);
    }

    [Fact]
    public async Task Handle_UsedToken_Throws400()
    {
        var (user, token, opaque) = ActiveReset();
        token.MarkUsed();
        _resetTokens.Setup(x => x.GetByTokenHashAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(token);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            CreateHandler().Handle(
                new ResetPasswordCommand(opaque, "PasswordNueva1!"), CancellationToken.None));

        Assert.Equal(UserErrors.InvalidResetToken, ex.Error);
    }

    [Fact]
    public async Task Handle_ExpiredToken_Throws400()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "juan@example.com" };
        var expired = PasswordResetToken.Create(
            user.Id, RefreshTokenFactory.Hash("cualquiera"), TimeSpan.FromHours(-1));
        _resetTokens.Setup(x => x.GetByTokenHashAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expired);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            CreateHandler().Handle(
                new ResetPasswordCommand("cualquiera", "PasswordNueva1!"), CancellationToken.None));

        Assert.Equal(UserErrors.InvalidResetToken, ex.Error);
    }
}
