using BuildingBlocks.Application.Common.Http;
using JobService.Application.Features.Jobs.ExtractJobSkills;
using MediatR;

namespace JobService.Api.Endpoints.Jobs;

/// <summary>
/// Extrae las skills requeridas de una vacante con IA (Etapa 2). La primera
/// llamada puede tardar ~30-60s (modelo local). Ai:Enabled=false -> 409.
/// </summary>
public sealed class ExtractJobSkillsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/jobs/{id:guid}/extract-skills", Handle)
            .WithName("ExtractJobSkills")
            .WithTags("Jobs")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"));
    }

    private static async Task<IResult> Handle(
        Guid id,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var response = await sender.Send(
            new ExtractJobSkillsCommand(id),
            cancellationToken);

        if (response is null)
            return Results.NotFound(Result.Failure("Job not found."));

        return Results.Ok(Result<Application.Features.Jobs.GetJobs.JobResponse>.Ok(
            response,
            "Skills extracted."));
    }
}
