using JobService.Domain.Entities;

namespace JobService.Domain.Repositories;

public interface IJobInsightRepository
{
    Task<JobInsight?> GetByJobIdAsync(Guid jobId, CancellationToken cancellationToken);

    Task AddAsync(JobInsight insight, CancellationToken cancellationToken);

    Task DeleteAsync(JobInsight insight, CancellationToken cancellationToken);
}
