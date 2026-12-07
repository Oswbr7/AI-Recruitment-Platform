using BuildingBlocks.Application.Common.Http;
using InterviewService.Application.Features.Interviews.GenerateQuestions;
using MediatR;

namespace InterviewService.Api.Endpoints.Interviews;

/// <summary>Lee el set de preguntas generadas de una entrevista (cache).</summary>
public sealed class GetInterviewQuestionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/interviews/{id:guid}/questions", Handle)
            .WithName("GetInterviewQuestions")
            .WithTags("Interviews")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"));
    }

    private static async Task<IResult> Handle(
        Guid id,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var response = await sender.Send(
            new GetInterviewQuestionsQuery(id),
            cancellationToken);

        if (response is null)
            return Results.NotFound(Result.Failure(
                "No questions for this interview yet. Generate them with POST."));

        return Results.Ok(Result<InterviewQuestionsResponse>.Ok(response));
    }
}
