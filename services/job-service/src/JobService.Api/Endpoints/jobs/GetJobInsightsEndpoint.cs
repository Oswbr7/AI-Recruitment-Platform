using BuildingBlocks.Application.Common.Http;
using JobService.Application.Features.Jobs.GetJobInsights;
using MediatR;

namespace JobService.Api.Endpoints.Jobs;

public sealed class GetJobInsightsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/jobs/{id:guid}/ai-insights", Handle)
            .WithName("GetJobInsights")
            .WithTags("Jobs")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"));
    }

    private static async Task<IResult> Handle(
        Guid id,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var response = await sender.Send(
            new GetJobInsightsQuery(id),
            cancellationToken);

        if (response is null)
            return Results.NotFound(Result.Failure("No AI insights for this job yet. Generate them with POST."));

        return Results.Ok(Result<JobInsightResponse>.Ok(response));
    }
}
