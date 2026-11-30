using System.Text.Json;
using InterviewService.Domain.Repositories;
using MediatR;

namespace InterviewService.Application.Features.Interviews.GenerateFeedbackSummary;

/// <summary>Lee el resumen de feedback cacheado de un candidato.</summary>
public sealed record GetFeedbackSummaryQuery(Guid CandidateId)
    : IRequest<FeedbackSummaryResponse?>;

public sealed class GetFeedbackSummaryQueryHandler
    : IRequestHandler<GetFeedbackSummaryQuery, FeedbackSummaryResponse?>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ICandidateFeedbackSummaryRepository _summaries;

    public GetFeedbackSummaryQueryHandler(ICandidateFeedbackSummaryRepository summaries)
    {
        _summaries = summaries;
    }

    public async Task<FeedbackSummaryResponse?> Handle(
        GetFeedbackSummaryQuery request,
        CancellationToken cancellationToken)
    {
        var summary = await _summaries.GetByCandidateIdAsync(
            request.CandidateId,
            cancellationToken);

        if (summary is null)
            return null;

        return new FeedbackSummaryResponse(
            summary.CandidateId,
            summary.Summary,
            DeserializeList(summary.Strengths),
            DeserializeList(summary.Concerns),
            summary.OverallRecommendation,
            summary.FeedbackCount,
            summary.Model,
            summary.CreatedAt);
    }

    private static List<string> DeserializeList(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json, Json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
