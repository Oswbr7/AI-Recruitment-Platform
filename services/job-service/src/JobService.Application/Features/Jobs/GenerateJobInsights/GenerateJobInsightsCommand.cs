using JobService.Application.Features.Jobs.GetJobInsights;
using MediatR;

namespace JobService.Application.Features.Jobs.GenerateJobInsights;

public sealed record GenerateJobInsightsCommand(Guid JobId)
    : IRequest<JobInsightResponse?>;
