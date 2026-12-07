using BuildingBlocks.Application.Common.Http;
using JobService.Application.Features.Jobs.GenerateJobInsights;
using MediatR;

namespace JobService.Api.Endpoints.Jobs;

/// <summary>
/// Genera (o regenera) los insights de IA de una vacante. Llamada al LLM
/// local — puede tardar ~30-60s; el frontend muestra estado de espera.
/// Ai:Enabled=false -> 409 con instrucciones (ver docs/ai-roadmap.md).
/// </summary>
public sealed class GenerateJobInsightsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/jobs/{id:guid}/ai-insights", Handle)
            .WithName("GenerateJobInsights")
            .WithTags("Jobs")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"));
    }

    private static async Task<IResult> Handle(
        Guid id,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var response = await sender.Send(
            new GenerateJobInsightsCommand(id),
            cancellationToken);

        if (response is null)
            return Results.NotFound(Result.Failure("Job not found."));

        return Results.Ok(Result<Application.Features.Jobs.GetJobInsights.JobInsightResponse>.Ok(
            response,
            "AI insights generated."));
    }
}
