using InterviewService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewService.Infrastructure.Persistence.Configurations;

public class InterviewQuestionSetConfiguration : IEntityTypeConfiguration<InterviewQuestionSet>
{
    public void Configure(EntityTypeBuilder<InterviewQuestionSet> builder)
    {
        builder.ToTable("InterviewQuestionSets");

        builder.HasKey(x => x.Id);

        // Un set por entrevista (regenerate lo reemplaza).
        builder.HasIndex(x => x.InterviewId)
            .IsUnique();

        builder.Property(x => x.Questions)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.Model)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.CreatedAt);
    }
}
