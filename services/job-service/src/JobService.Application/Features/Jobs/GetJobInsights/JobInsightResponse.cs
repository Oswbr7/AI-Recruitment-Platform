namespace JobService.Application.Features.Jobs.GetJobInsights;

public sealed class JobInsightResponse
{
    public Guid JobId { get; init; }

    public string Summary { get; init; } = string.Empty;

    public List<string> RequiredSkills { get; init; } = [];

    public string SeniorityEstimate { get; init; } = string.Empty;

    public List<string> InterviewFocus { get; init; } = [];

    public string Model { get; init; } = string.Empty;

    public DateTime CreatedAt { get; init; }
}
