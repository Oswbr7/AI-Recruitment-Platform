using AiService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pgvector;

namespace AiService.Infrastructure.Persistence.Configurations;

public class DocumentEmbeddingConfiguration : IEntityTypeConfiguration<DocumentEmbedding>
{
    public void Configure(EntityTypeBuilder<DocumentEmbedding> builder)
    {
        builder.ToTable("DocumentEmbeddings");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.SourceType)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.SourceId)
            .IsRequired();

        builder.Property(x => x.Text)
            .HasColumnType("text")
            .IsRequired();

        // float[] del dominio <-> Vector de pgvector (768 dims,
        // nomic-embed-text). La conversión vive aquí: el dominio no conoce
        // la librería Pgvector.
        builder.Property(x => x.Embedding)
            .HasConversion(
                v => new Vector(v),
                v => v.ToArray())
            .HasColumnType($"vector({DocumentEmbedding.Dimensions})")
            .IsRequired();

        builder.Property(x => x.UpdatedAt);

        // Upsert por (tipo, id): un documento por entidad indexada.
        builder.HasIndex(x => new { x.SourceType, x.SourceId })
            .IsUnique();
    }
}
