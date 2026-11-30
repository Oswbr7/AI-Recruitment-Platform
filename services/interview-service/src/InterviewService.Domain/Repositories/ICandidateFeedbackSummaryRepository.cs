using InterviewService.Domain.Entities;

namespace InterviewService.Domain.Repositories;

public interface ICandidateFeedbackSummaryRepository
{
    Task<CandidateFeedbackSummary?> GetByCandidateIdAsync(
        Guid candidateId,
        CancellationToken cancellationToken);

    Task AddAsync(CandidateFeedbackSummary summary, CancellationToken cancellationToken);

    Task DeleteAsync(CandidateFeedbackSummary summary, CancellationToken cancellationToken);
}
