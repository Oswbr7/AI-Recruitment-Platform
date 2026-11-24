using JobService.Application.Features.Jobs.GetJobInsights;
using MediatR;

namespace JobService.Application.Features.Jobs.GetJobInsights;

public sealed record GetJobInsightsQuery(Guid JobId)
    : IRequest<JobInsightResponse?>;
