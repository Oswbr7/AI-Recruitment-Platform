namespace AuthService.Application.Features.Auth.Login;

/// <summary>
/// Contrato de respuesta de login/refresh. Coincide con el tipo
/// LoginResponse del frontend: accessToken, expiresAt, user y refreshToken
/// (C2 auth: el access token vive 1h y se renueva con el refresh).
/// </summary>
public sealed record LoginResponse(
    string AccessToken,
    DateTime ExpiresAt,
    UserSummary User,
    string RefreshToken);

public sealed record UserSummary(
    Guid Id,
    string FullName,
    string Email,
    string Role);
