using BuildingBlocks.Application.Common.Http;
using InterviewService.Application.Features.Interviews.GenerateQuestions;
using MediatR;

namespace InterviewService.Api.Endpoints.Interviews;

/// <summary>
/// Genera (o regenera) preguntas de entrevista personalizadas con IA.
/// El cliente envía enriquecimiento opcional (candidato/vacante que ya
/// tiene cargados). Puede tardar ~30-60s con el modelo local.
/// </summary>
public sealed class GenerateInterviewQuestionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/interviews/{id:guid}/questions", Handle)
            .WithName("GenerateInterviewQuestions")
            .WithTags("Interviews")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"));
    }

    private static async Task<IResult> Handle(
        Guid id,
        GenerateInterviewQuestionsRequest? request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var response = await sender.Send(
            new GenerateInterviewQuestionsCommand(
                id,
                request?.CandidateHeadline,
                request?.CandidateSkills,
                request?.JobTitle,
                request?.JobSkills),
            cancellationToken);

        if (response is null)
            return Results.NotFound(Result.Failure("Interview not found."));

        return Results.Ok(Result<InterviewQuestionsResponse>.Ok(
            response,
            "Interview questions generated."));
    }
}

public sealed record GenerateInterviewQuestionsRequest(
    string? CandidateHeadline,
    List<string>? CandidateSkills,
    string? JobTitle,
    List<string>? JobSkills);
