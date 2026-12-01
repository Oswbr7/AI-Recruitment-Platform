using AuthService.Application.Abstractions.Persistence;
using AuthService.Application.Abstractions.Security;
using AuthService.Application.Common.Errors;
using AuthService.Application.Common.Security;
using AuthService.Application.Features.Auth.Commands;
using AuthService.Domain.Entities;
using BuildingBlocks.Application.Common.Errors;
using MediatR;

namespace AuthService.Application.Features.Auth.ResetPassword;

public sealed class ForgotPasswordHandler
    : IRequestHandler<ForgotPasswordCommand, ForgotPasswordResult>
{
    /// <summary>Vida del token de restablecimiento (1 hora).</summary>
    public static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(1);

    private readonly IUserRepository _users;
    private readonly IPasswordResetTokenRepository _resetTokens;
    private readonly IUnitOfWork _unitOfWork;

    public ForgotPasswordHandler(
        IUserRepository users,
        IPasswordResetTokenRepository resetTokens,
        IUnitOfWork unitOfWork)
    {
        _users = users;
        _resetTokens = resetTokens;
        _unitOfWork = unitOfWork;
    }

    public async Task<ForgotPasswordResult> Handle(
        ForgotPasswordCommand request,
        CancellationToken cancellationToken)
    {
        var user = await _users.GetByEmailAsync(request.Email);

        // Anti-enumeración: si el email no existe, la respuesta es la MISMA
        // (sin token). No se revela qué emails están registrados.
        if (user is null)
            return new ForgotPasswordResult(null);

        var opaqueToken = RefreshTokenFactory.NewToken();

        await _resetTokens.AddAsync(
            PasswordResetToken.Create(
                user.Id,
                RefreshTokenFactory.Hash(opaqueToken),
                TokenLifetime),
            cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // El token en claro solo sale del handler; quien lo entrega (email
        // futuro, o el dev-mode del endpoint) decide cómo mostrarlo.
        return new ForgotPasswordResult(opaqueToken);
    }
}

public sealed class ResetPasswordHandler
    : IRequestHandler<ResetPasswordCommand, Unit>
{
    private readonly IUserRepository _users;
    private readonly IPasswordResetTokenRepository _resetTokens;
    private readonly IPasswordHasher _hasher;
    private readonly IUnitOfWork _unitOfWork;

    public ResetPasswordHandler(
        IUserRepository users,
        IPasswordResetTokenRepository resetTokens,
        IPasswordHasher hasher,
        IUnitOfWork unitOfWork)
    {
        _users = users;
        _resetTokens = resetTokens;
        _hasher = hasher;
        _unitOfWork = unitOfWork;
    }

    public async Task<Unit> Handle(
        ResetPasswordCommand request,
        CancellationToken cancellationToken)
    {
        var stored = await _resetTokens.GetByTokenHashAsync(
            RefreshTokenFactory.Hash(request.Token),
            cancellationToken);

        if (stored is null || !stored.IsActive(DateTime.UtcNow))
            throw new DomainException(UserErrors.InvalidResetToken);

        var user = await _users.GetByIdAsync(stored.UserId);

        if (user is null)
            throw new DomainException(UserErrors.InvalidResetToken);

        user.PasswordHash = _hasher.Hash(request.NewPassword);

        stored.MarkUsed();

        await _users.UpdateAsync(user);
        await _resetTokens.UpdateAsync(stored, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
