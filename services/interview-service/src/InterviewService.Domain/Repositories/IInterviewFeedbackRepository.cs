using InterviewService.Domain.Entities;

namespace InterviewService.Domain.Repositories;

public interface IInterviewFeedbackRepository
{
    Task AddAsync(InterviewFeedback feedback, CancellationToken cancellationToken);

    Task<List<InterviewFeedback>> GetByInterviewIdAsync(Guid interviewId, CancellationToken cancellationToken);

    /// <summary>
    /// Todos los feedbacks del candidato a través de sus entrevistas
    /// (resumen de feedback con IA, E5+). Join Interview→Feedback.
    /// </summary>
    Task<List<InterviewFeedback>> GetByCandidateIdAsync(
        Guid candidateId,
        CancellationToken cancellationToken);
}
