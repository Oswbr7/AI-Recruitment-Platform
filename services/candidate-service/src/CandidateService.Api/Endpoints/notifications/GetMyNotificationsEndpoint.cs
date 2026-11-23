using System.Security.Claims;
using BuildingBlocks.Application.Common.Http;
using CandidateService.Application.Features.Notifications.GetMyNotifications;
using MediatR;

namespace CandidateService.Api.Endpoints.Notifications;

public sealed class GetMyNotificationsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/notifications/mine", Handle)
            .WithName("GetMyNotifications")
            .WithTags("Notifications")
            .RequireAuthorization();
    }

    private static async Task<IResult> Handle(
        ClaimsPrincipal principal,
        ISender sender,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 20)
    {
        var userId = Guid.Parse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? principal.FindFirstValue("sub")
                ?? throw new InvalidOperationException("El JWT no contiene el claim 'sub'."));

        var response = await sender.Send(
            new GetMyNotificationsQuery(userId, page, pageSize),
            cancellationToken);

        return Results.Ok(Result<MyNotificationsResponse>.Ok(response));
    }
}
