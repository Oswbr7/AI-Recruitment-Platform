using InterviewService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewService.Infrastructure.Persistence.Configurations;

public class CandidateFeedbackSummaryConfiguration : IEntityTypeConfiguration<CandidateFeedbackSummary>
{
    public void Configure(EntityTypeBuilder<CandidateFeedbackSummary> builder)
    {
        builder.ToTable("CandidateFeedbackSummaries");

        builder.HasKey(x => x.Id);

        // Un resumen cacheado por candidato (regenerate lo reemplaza).
        builder.HasIndex(x => x.CandidateId)
            .IsUnique();

        builder.Property(x => x.Summary)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.Strengths)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.Concerns)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.OverallRecommendation)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.FeedbackCount);

        builder.Property(x => x.Model)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.CreatedAt);
    }
}
