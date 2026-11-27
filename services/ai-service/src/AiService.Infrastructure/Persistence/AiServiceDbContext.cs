using AiService.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AiService.Infrastructure.Persistence;

public class AiServiceDbContext : DbContext
{
    public AiServiceDbContext(
        DbContextOptions<AiServiceDbContext> options)
        : base(options)
    {
    }

    public DbSet<DocumentEmbedding> DocumentEmbeddings => Set<DocumentEmbedding>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // pgvector: habilita el tipo vector en el modelo (E5).
        modelBuilder.HasPostgresExtension("vector");

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(AiServiceDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
