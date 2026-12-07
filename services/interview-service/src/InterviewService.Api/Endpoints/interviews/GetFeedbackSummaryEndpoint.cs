using BuildingBlocks.Application.Common.Http;
using InterviewService.Application.Features.Interviews.GenerateFeedbackSummary;
using MediatR;

namespace InterviewService.Api.Endpoints.Interviews;

/// <summary>Lee el resumen de feedback cacheado de un candidato.</summary>
public sealed class GetFeedbackSummaryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/candidates/{candidateId:guid}/feedback-summary", Handle)
            .WithName("GetFeedbackSummary")
            .WithTags("Interviews")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"));
    }

    private static async Task<IResult> Handle(
        Guid candidateId,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var response = await sender.Send(
            new GetFeedbackSummaryQuery(candidateId),
            cancellationToken);

        if (response is null)
            return Results.NotFound(Result.Failure(
                "No feedback summary for this candidate yet. Generate it with POST."));

        return Results.Ok(Result<FeedbackSummaryResponse>.Ok(response));
    }
}
