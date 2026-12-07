using CandidateService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CandidateService.Infrastructure.Persistence.Configurations;

public class OfferConfiguration : IEntityTypeConfiguration<Offer>
{
    public void Configure(EntityTypeBuilder<Offer> builder)
    {
        builder.ToTable("Offers");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.JobApplicationId)
            .IsRequired();

        builder.Property(x => x.SalaryAmount)
            .HasPrecision(18, 2);

        builder.Property(x => x.SalaryCurrency)
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(x => x.ExpiresAt)
            .IsRequired();

        builder.Property(x => x.Message)
            .HasColumnType("text");

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.OfferedAt)
            .IsRequired();

        builder.Property(x => x.RespondedAt);

        // Ruta caliente: la oferta activa / última de una aplicación.
        builder.HasIndex(x => x.JobApplicationId);
    }
}
