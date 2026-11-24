using JobService.Domain.Entities;
using JobService.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace JobService.Infrastructure.Persistence.Repositories;

public class JobInsightRepository : IJobInsightRepository
{
    private readonly ApplicationDbContext _context;

    public JobInsightRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<JobInsight?> GetByJobIdAsync(Guid jobId, CancellationToken cancellationToken)
    {
        return await _context.JobInsights
            .FirstOrDefaultAsync(x => x.JobId == jobId, cancellationToken);
    }

    public async Task AddAsync(JobInsight insight, CancellationToken cancellationToken)
    {
        await _context.JobInsights.AddAsync(insight, cancellationToken);
    }

    public Task DeleteAsync(JobInsight insight, CancellationToken cancellationToken)
    {
        _context.JobInsights.Remove(insight);

        return Task.CompletedTask;
    }
}
