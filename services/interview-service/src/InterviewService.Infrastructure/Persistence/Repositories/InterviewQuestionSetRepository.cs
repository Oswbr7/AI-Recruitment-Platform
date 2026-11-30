using InterviewService.Domain.Entities;
using InterviewService.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace InterviewService.Infrastructure.Persistence.Repositories;

public class InterviewQuestionSetRepository : IInterviewQuestionSetRepository
{
    private readonly ApplicationDbContext _context;

    public InterviewQuestionSetRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<InterviewQuestionSet?> GetByInterviewIdAsync(
        Guid interviewId,
        CancellationToken cancellationToken)
    {
        return await _context.InterviewQuestionSets
            .FirstOrDefaultAsync(x => x.InterviewId == interviewId, cancellationToken);
    }

    public async Task AddAsync(InterviewQuestionSet questionSet, CancellationToken cancellationToken)
    {
        await _context.InterviewQuestionSets.AddAsync(questionSet, cancellationToken);
    }

    public Task DeleteAsync(InterviewQuestionSet questionSet, CancellationToken cancellationToken)
    {
        _context.InterviewQuestionSets.Remove(questionSet);

        return Task.CompletedTask;
    }
}
