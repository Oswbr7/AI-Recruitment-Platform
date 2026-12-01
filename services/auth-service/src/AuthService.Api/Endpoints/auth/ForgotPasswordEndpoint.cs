using AuthService.Application.Features.Auth.Commands;
using BuildingBlocks.Application.Common.Http;
using MediatR;

namespace AuthService.Api.Endpoints.Auth;

/// <summary>
/// Solicita restablecimiento de contraseña (C3 auth). Respuesta uniforme
/// (anti-enumeración). DEV-MODE: en Development la respuesta incluye
/// devResetToken para poder probar el flujo sin servicio de email (la
/// entrega por email es trabajo futuro).
/// </summary>
public sealed class ForgotPasswordEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/forgot-password", Handle)
            .WithName("ForgotPassword")
            .WithTags("Auth");
    }

    private static async Task<IResult> Handle(
        ForgotPasswordRequest request,
        IConfiguration configuration,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ForgotPasswordCommand(request.Email),
            cancellationToken);

        // Dev-mode explícito (sin servicio de email): expone el token SOLO
        // si Auth:ExposeResetTokenInResponse=true (appsettings.Development).
        var exposeToken = configuration.GetValue<bool>("Auth:ExposeResetTokenInResponse");

        return Results.Ok(Result<ForgotPasswordResponse>.Ok(new ForgotPasswordResponse(
            "Si el email está registrado, recibirás instrucciones para restablecer tu contraseña.",
            exposeToken ? result.DevResetToken : null)));
    }
}

public sealed record ForgotPasswordRequest(string Email);

public sealed record ForgotPasswordResponse(
    string Message,
    string? DevResetToken);
