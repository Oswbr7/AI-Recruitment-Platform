using BuildingBlocks.Application.Common.Http;
using CandidateService.Application.Features.Candidates.ExtractCandidateSkills;
using MediatR;

namespace CandidateService.Api.Endpoints.Candidates;

/// <summary>
/// Extrae las skills del candidato con IA (Etapa 2). La primera llamada
/// puede tardar ~30-60s (modelo local). Ai:Enabled=false -> 409.
/// </summary>
public sealed class ExtractCandidateSkillsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/candidates/{id:guid}/extract-skills", Handle)
            .WithName("ExtractCandidateSkills")
            .WithTags("Candidates")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"));
    }

    private static async Task<IResult> Handle(
        Guid id,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var response = await sender.Send(
            new ExtractCandidateSkillsCommand(id),
            cancellationToken);

        if (response is null)
            return Results.NotFound(Result.Failure("Candidate not found."));

        return Results.Ok(Result<Application.Features.Candidates.GetCandidates.CandidateResponse>.Ok(
            response,
            "Skills extracted."));
    }
}
