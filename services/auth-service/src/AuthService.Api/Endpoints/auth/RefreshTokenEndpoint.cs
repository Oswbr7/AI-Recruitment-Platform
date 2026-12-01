using AuthService.Application.Features.Auth.Commands;
using AuthService.Application.Features.Auth.Login;
using MediatR;

namespace AuthService.Api.Endpoints.Auth;

/// <summary>
/// Renueva el access token rotando el refresh token (C2 auth): el token
/// usado queda revocado; reusarlo devuelve 401. Anónimo (es la vía para
/// renovar una sesión expirada).
/// </summary>
public sealed class RefreshTokenEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/refresh", Handle)
            .WithName("RefreshToken")
            .WithTags("Auth");
    }

    private static async Task<IResult> Handle(
        RefreshTokenRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var response = await sender.Send(
            new RefreshTokenCommand(request.RefreshToken),
            cancellationToken);

        return Results.Ok(response);
    }
}

public sealed record RefreshTokenRequest(string RefreshToken);
