using InterviewService.Domain.Entities;

namespace InterviewService.Domain.Repositories;

public interface IInterviewQuestionSetRepository
{
    Task<InterviewQuestionSet?> GetByInterviewIdAsync(
        Guid interviewId,
        CancellationToken cancellationToken);

    Task AddAsync(InterviewQuestionSet questionSet, CancellationToken cancellationToken);

    Task DeleteAsync(InterviewQuestionSet questionSet, CancellationToken cancellationToken);
}
