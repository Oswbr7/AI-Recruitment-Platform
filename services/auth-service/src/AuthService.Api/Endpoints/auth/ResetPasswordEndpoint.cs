using AuthService.Application.Features.Auth.Commands;
using BuildingBlocks.Application.Common.Http;
using MediatR;

namespace AuthService.Api.Endpoints.Auth;

/// <summary>
/// Restablece la contraseña con un token válido (un solo uso, 1h de vida).
/// Token inválido/expirado/usado: 400 vía DomainException.
/// </summary>
public sealed class ResetPasswordEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/reset-password", Handle)
            .WithName("ResetPassword")
            .WithTags("Auth");
    }

    private static async Task<IResult> Handle(
        ResetPasswordRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new ResetPasswordCommand(request.Token, request.NewPassword),
            cancellationToken);

        return Results.Ok(Result.Ok("Password reset. You can now sign in."));
    }
}

public sealed record ResetPasswordRequest(
    string Token,
    string NewPassword);
