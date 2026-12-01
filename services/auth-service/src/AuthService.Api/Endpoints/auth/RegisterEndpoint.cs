using AuthService.Application.Features.Auth.Commands;
using BuildingBlocks.Application.Common.Http;
using MediatR;

namespace AuthService.Api.Endpoints.Auth;

public sealed class RegisterEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/register", Handle)
            .WithName("Register")
            .WithTags("Auth");
    }

    private static async Task<IResult> Handle(
        RegisterUserCommand command,
        ISender sender,
        CancellationToken cancellationToken)
    {
        // Email duplicado: DomainException -> 409 vía GlobalExceptionHandler.
        var userId = await sender.Send(command, cancellationToken);

        return Results.Ok(Result<Guid>.Ok(userId));
    }
}
