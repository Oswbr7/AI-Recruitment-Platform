using InterviewService.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace InterviewService.Infrastructure.Persistence;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Interview> Interviews => Set<Interview>();

    public DbSet<InterviewFeedback> InterviewFeedbacks => Set<InterviewFeedback>();

    public DbSet<InterviewQuestionSet> InterviewQuestionSets => Set<InterviewQuestionSet>();

    public DbSet<CandidateFeedbackSummary> CandidateFeedbackSummaries => Set<CandidateFeedbackSummary>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(ApplicationDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
