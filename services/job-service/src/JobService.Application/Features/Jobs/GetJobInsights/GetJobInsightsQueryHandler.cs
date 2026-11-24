using JobService.Domain.Repositories;
using MediatR;

namespace JobService.Application.Features.Jobs.GetJobInsights;

public sealed class GetJobInsightsQueryHandler
    : IRequestHandler<GetJobInsightsQuery, JobInsightResponse?>
{
    private readonly IJobInsightRepository _insights;

    public GetJobInsightsQueryHandler(IJobInsightRepository insights)
    {
        _insights = insights;
    }

    public async Task<JobInsightResponse?> Handle(
        GetJobInsightsQuery request,
        CancellationToken cancellationToken)
    {
        var insight = await _insights.GetByJobIdAsync(request.JobId, cancellationToken);

        return insight?.ToResponse();
    }
}
