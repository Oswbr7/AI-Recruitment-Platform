using System.Security.Claims;
using BuildingBlocks.Application.Common.Http;
using CandidateService.Application.Features.Notifications.MarkRead;
using MediatR;

namespace CandidateService.Api.Endpoints.Notifications;

public sealed class MarkNotificationReadEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/notifications/{id:guid}/read", Handle)
            .WithName("MarkNotificationRead")
            .WithTags("Notifications")
            .RequireAuthorization();
    }

    private static async Task<IResult> Handle(
        Guid id,
        ClaimsPrincipal principal,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var userId = Guid.Parse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? principal.FindFirstValue("sub")
                ?? throw new InvalidOperationException("El JWT no contiene el claim 'sub'."));

        var marked = await sender.Send(
            new MarkNotificationReadCommand(id, userId),
            cancellationToken);

        // 404 tambien cuando la notificacion es de OTRO usuario (no filtrar
        // la existencia de ids ajenos).
        if (!marked)
            return Results.NotFound(Result.Failure("Notification not found."));

        return Results.Ok(Result.Ok("Notification marked as read."));
    }
}
