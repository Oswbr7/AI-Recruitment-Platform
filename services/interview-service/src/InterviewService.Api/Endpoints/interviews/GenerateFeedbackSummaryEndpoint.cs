using BuildingBlocks.Application.Common.Http;
using InterviewService.Application.Features.Interviews.GenerateFeedbackSummary;
using MediatR;

namespace InterviewService.Api.Endpoints.Interviews;

/// <summary>
/// Genera (o regenera) el resumen de feedback del candidato con IA:
/// agrega todos los feedbacks de sus entrevistas. 409 si el candidato no
/// tiene feedbacks todavía. Puede tardar ~30-60s con el modelo local.
/// </summary>
public sealed class GenerateFeedbackSummaryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/candidates/{candidateId:guid}/feedback-summary", Handle)
            .WithName("GenerateFeedbackSummary")
            .WithTags("Interviews")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"));
    }

    private static async Task<IResult> Handle(
        Guid candidateId,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var response = await sender.Send(
            new GenerateFeedbackSummaryCommand(candidateId),
            cancellationToken);

        return Results.Ok(Result<FeedbackSummaryResponse>.Ok(
            response!,
            "Feedback summary generated."));
    }
}
