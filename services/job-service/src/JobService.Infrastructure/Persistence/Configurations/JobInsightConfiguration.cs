using JobService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobService.Infrastructure.Persistence.Configurations;

public class JobInsightConfiguration : IEntityTypeConfiguration<JobInsight>
{
    public void Configure(EntityTypeBuilder<JobInsight> builder)
    {
        builder.ToTable("JobInsights");

        builder.HasKey(x => x.Id);

        // Una cache de insights por vacante (el regenerate la reemplaza).
        builder.HasIndex(x => x.JobId)
            .IsUnique();

        builder.Property(x => x.Summary)
            .HasColumnType("text")
            .IsRequired();

        // JSON serializado (string[]); texto plano por compatibilidad
        // provider-agnóstica (Npgsql e InMemory).
        builder.Property(x => x.RequiredSkills)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.SeniorityEstimate)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.InterviewFocus)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.Model)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.CreatedAt);
    }
}
