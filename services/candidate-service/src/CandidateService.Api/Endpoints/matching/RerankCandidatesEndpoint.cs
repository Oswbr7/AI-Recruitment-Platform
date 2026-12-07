using BuildingBlocks.Application.Common.Http;
using CandidateService.Application.Features.Matching.RerankCandidates;
using MediatR;

namespace CandidateService.Api.Endpoints.Matching;

/// <summary>
/// Re-ranking de candidatos con IA (Etapa 4, docs/ai-roadmap.md): el
/// cliente manda la vacante + los ids del top-N determinístico y compara
/// el orden de la IA contra su baseline. Puede tardar ~30-90s con el
/// modelo local según el número de candidatos.
/// </summary>
public sealed class RerankCandidatesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/matching/rerank", Handle)
            .WithName("RerankCandidates")
            .WithTags("Matching")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"));
    }

    private static async Task<IResult> Handle(
        RerankCandidatesCommand command,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var response = await sender.Send(command, cancellationToken);

        if (response is null)
            return Results.NotFound(Result.Failure("None of the given candidates were found."));

        return Results.Ok(Result<RerankResult>.Ok(response, "Candidates re-ranked."));
    }
}
