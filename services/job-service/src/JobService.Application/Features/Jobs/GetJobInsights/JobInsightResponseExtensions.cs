using System.Text.Json;
using JobService.Domain.Entities;

namespace JobService.Application.Features.Jobs.GetJobInsights;

public static class JobInsightResponseExtensions
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static JobInsightResponse ToResponse(this JobInsight insight)
    {
        return new JobInsightResponse
        {
            JobId = insight.JobId,
            Summary = insight.Summary,
            RequiredSkills = DeserializeList(insight.RequiredSkills),
            SeniorityEstimate = insight.SeniorityEstimate,
            InterviewFocus = DeserializeList(insight.InterviewFocus),
            Model = insight.Model,
            CreatedAt = insight.CreatedAt,
        };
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
