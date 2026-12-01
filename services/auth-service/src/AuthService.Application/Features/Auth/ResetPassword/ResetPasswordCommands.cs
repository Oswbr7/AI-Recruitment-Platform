using MediatR;

namespace AuthService.Application.Features.Auth.Commands;

/// <summary>
/// Solicita un token de restablecimiento de contraseña (C3 auth). La
/// respuesta NO revela si el email existe (anti-enumeración). La entrega
/// por email es trabajo futuro; en Development el endpoint devuelve el
/// token en la respuesta (dev-mode documentado).
/// </summary>
public sealed record ForgotPasswordCommand(string Email)
    : IRequest<ForgotPasswordResult>;

/// <summary>Token opaco generado (solo se expone en dev-mode).</summary>
public sealed record ForgotPasswordResult(string? DevResetToken);

/// <summary>
/// Restablece la contraseña con un token válido (un solo uso, 1h).
/// </summary>
public sealed record ResetPasswordCommand(string Token, string NewPassword)
    : IRequest<Unit>;
