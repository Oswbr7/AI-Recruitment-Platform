using System.Security.Claims;
using CandidateService.Application.Features.Applications.Common;
using CandidateService.Application.Features.Applications.GetApplicationOffer;
using BuildingBlocks.Application.Common.Http;
using MediatR;

namespace CandidateService.Api.Endpoints.Applications;

/// <summary>
/// Oferta más reciente de una aplicación. Manager (Admin/Recruiter) la ve
/// siempre; el Candidate solo la de sus propias aplicaciones (propiedad
/// resuelta con el sub del JWT en el handler).
/// </summary>
public sealed class GetApplicationOfferEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/applications/{id:guid}/offer", Handle)
            .WithName("GetApplicationOffer")
            .WithTags("Applications")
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

        var isManager = principal.IsInRole("Admin") || principal.IsInRole("Recruiter");

        var response = await sender.Send(
            new GetApplicationOfferQuery(id, userId, isManager),
            cancellationToken);

        if (response is null)
            return Results.NotFound(Result.Failure("No offer found for this application."));

        return Results.Ok(Result<OfferResponse>.Ok(response));
    }
}
