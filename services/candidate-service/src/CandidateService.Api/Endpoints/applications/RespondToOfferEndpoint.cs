using System.Security.Claims;
using CandidateService.Application.Features.Applications.Common;
using CandidateService.Application.Features.Applications.RespondToOffer;
using BuildingBlocks.Application.Common.Http;
using MediatR;

namespace CandidateService.Api.Endpoints.Applications;

/// <summary>
/// El candidato responde la oferta activa de su aplicación (propiedad
/// verificada con el sub del JWT — un Candidate no puede responder por otro,
/// y un manager no responde por el candidato: la empresa rescinde).
/// </summary>
public sealed class RespondToOfferEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/applications/{id:guid}/offer/accept", HandleAccept)
            .WithName("AcceptOffer")
            .WithTags("Applications")
            .RequireAuthorization();

        app.MapPost("/api/applications/{id:guid}/offer/decline", HandleDecline)
            .WithName("DeclineOffer")
            .WithTags("Applications")
            .RequireAuthorization();
    }

    private static Task<IResult> HandleAccept(
        Guid id,
        ClaimsPrincipal principal,
        ISender sender,
        CancellationToken cancellationToken) =>
        Handle(id, accept: true, principal, sender, cancellationToken);

    private static Task<IResult> HandleDecline(
        Guid id,
        ClaimsPrincipal principal,
        ISender sender,
        CancellationToken cancellationToken) =>
        Handle(id, accept: false, principal, sender, cancellationToken);

    private static async Task<IResult> Handle(
        Guid id,
        bool accept,
        ClaimsPrincipal principal,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var userId = Guid.Parse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? principal.FindFirstValue("sub")
                ?? throw new InvalidOperationException("El JWT no contiene el claim 'sub'."));

        var response = await sender.Send(
            new RespondToOfferCommand(id, userId, accept),
            cancellationToken);

        if (response is null)
            return Results.NotFound(Result.Failure("Application not found."));

        return Results.Ok(Result<OfferResponse>.Ok(response));
    }
}
