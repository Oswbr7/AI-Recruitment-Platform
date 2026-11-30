using BuildingBlocks.Application.Abstractions.AI;
using InterviewService.Domain.Repositories;
using MediatR;

namespace InterviewService.Application.Features.Interviews.GenerateQuestions;

/// <summary>Lee el set de preguntas cacheado de una entrevista.</summary>
public sealed record GetInterviewQuestionsQuery(Guid InterviewId)
    : IRequest<InterviewQuestionsResponse?>;

public sealed class GetInterviewQuestionsQueryHandler
    : IRequestHandler<GetInterviewQuestionsQuery, InterviewQuestionsResponse?>
{
    private static readonly System.Text.Json.JsonSerializerOptions Json =
        new(System.Text.Json.JsonSerializerDefaults.Web);

    private readonly IInterviewQuestionSetRepository _questionSets;

    public GetInterviewQuestionsQueryHandler(IInterviewQuestionSetRepository questionSets)
    {
        _questionSets = questionSets;
    }

    public async Task<InterviewQuestionsResponse?> Handle(
        GetInterviewQuestionsQuery request,
        CancellationToken cancellationToken)
    {
        var questionSet = await _questionSets.GetByInterviewIdAsync(
            request.InterviewId,
            cancellationToken);

        if (questionSet is null)
            return null;

        var questions = System.Text.Json.JsonSerializer
            .Deserialize<List<Domain.Entities.InterviewQuestion>>(questionSet.Questions, Json) ?? [];

        return new InterviewQuestionsResponse(
            questionSet.InterviewId,
            questions,
            questionSet.Model,
            questionSet.CreatedAt);
    }
}
