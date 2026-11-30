using InterviewService.Domain.Entities;
using InterviewService.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace InterviewService.Infrastructure.Persistence.Repositories;

public class CandidateFeedbackSummaryRepository : ICandidateFeedbackSummaryRepository
{
    private readonly ApplicationDbContext _context;

    public CandidateFeedbackSummaryRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<CandidateFeedbackSummary?> GetByCandidateIdAsync(
        Guid candidateId,
        CancellationToken cancellationToken)
    {
        return await _context.CandidateFeedbackSummaries
            .FirstOrDefaultAsync(x => x.CandidateId == candidateId, cancellationToken);
    }

    public async Task AddAsync(
        CandidateFeedbackSummary summary,
        CancellationToken cancellationToken)
    {
        await _context.CandidateFeedbackSummaries.AddAsync(summary, cancellationToken);
    }

    public Task DeleteAsync(
        CandidateFeedbackSummary summary,
        CancellationToken cancellationToken)
    {
        _context.CandidateFeedbackSummaries.Remove(summary);

        return Task.CompletedTask;
    }
}
