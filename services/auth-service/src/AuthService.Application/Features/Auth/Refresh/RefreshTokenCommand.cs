using AuthService.Application.Features.Auth.Login;
using MediatR;

namespace AuthService.Application.Features.Auth.Commands;

/// <summary>
/// Renueva el access token (C2 auth): rota el refresh token — el anterior
/// queda revocado y reemplazado; reusar un token revocado es 401.
/// </summary>
public sealed record RefreshTokenCommand(string RefreshToken)
    : IRequest<LoginResponse>;

/// <summary>Cierra sesión: revoca el refresh token (idempotente).</summary>
public sealed record LogoutCommand(string RefreshToken)
    : IRequest<Unit>;
