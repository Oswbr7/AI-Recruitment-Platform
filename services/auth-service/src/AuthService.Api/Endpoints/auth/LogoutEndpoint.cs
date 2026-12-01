using AuthService.Application.Features.Auth.Commands;
using BuildingBlocks.Application.Common.Http;
using MediatR;

namespace AuthService.Api.Endpoints.Auth;

/// <summary>
/// Cierra sesión revocando el refresh token (idempotente). Requiere sesión.
/// </summary>
public sealed class LogoutEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/logout", Handle)
            .WithName("Logout")
            .WithTags("Auth")
            .RequireAuthorization();
    }

    private static async Task<IResult> Handle(
        LogoutRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new LogoutCommand(request.RefreshToken),
            cancellationToken);

        return Results.Ok(Result.Ok("Logged out."));
    }
}

public sealed record LogoutRequest(string RefreshToken);
