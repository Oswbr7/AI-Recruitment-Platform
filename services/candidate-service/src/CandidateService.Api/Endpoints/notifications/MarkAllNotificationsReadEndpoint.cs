using System.Security.Claims;
using BuildingBlocks.Application.Common.Http;
using CandidateService.Application.Features.Notifications.MarkRead;
using MediatR;

namespace CandidateService.Api.Endpoints.Notifications;

public sealed class MarkAllNotificationsReadEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/notifications/read-all", Handle)
            .WithName("MarkAllNotificationsRead")
            .WithTags("Notifications")
            .RequireAuthorization();
    }

    private static async Task<IResult> Handle(
        ClaimsPrincipal principal,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var userId = Guid.Parse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? principal.FindFirstValue("sub")
                ?? throw new InvalidOperationException("El JWT no contiene el claim 'sub'."));

        var updated = await sender.Send(
            new MarkAllNotificationsReadCommand(userId),
            cancellationToken);

        return Results.Ok(Result.Ok($"{updated} notification(s) marked as read."));
    }
}
