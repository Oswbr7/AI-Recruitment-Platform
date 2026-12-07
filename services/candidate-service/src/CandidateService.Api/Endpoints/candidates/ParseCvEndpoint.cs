using BuildingBlocks.Application.Common.Http;
using CandidateService.Application.Features.Candidates.ParseCv;
using MediatR;

namespace CandidateService.Api.Endpoints.Candidates;

/// <summary>
/// La IA lee el CV y estructura el perfil del candidato (headline, summary,
/// experiencia, skills). Puede tardar ~30-60s con el modelo local.
/// </summary>
public sealed class ParseCvEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/candidates/{id:guid}/cv/parse", Handle)
            .WithName("ParseCv")
            .WithTags("Candidates")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"));
    }

    private static async Task<IResult> Handle(
        Guid id,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var response = await sender.Send(
            new ParseCvCommand(id),
            cancellationToken);

        if (response is null)
            return Results.NotFound(Result.Failure("Candidate not found."));

        return Results.Ok(Result<Application.Features.Candidates.GetCandidates.CandidateResponse>.Ok(
            response,
            "CV parsed and profile updated."));
    }
}
