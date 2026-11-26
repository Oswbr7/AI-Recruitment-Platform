using BuildingBlocks.Infrastructure.Health;
using BuildingBlocks.Infrastructure.Services;
using JobService.Domain.Repositories;
using JobService.Infrastructure.Persistence;
using JobService.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JobService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("No connection string configured (DefaultConnection/Postgres).");

        services.AddDbContext<ApplicationDbContext>(options =>
        {
            options.UseNpgsql(connectionString);
        });

        services.AddScoped<IJobRepository, JobRepository>();
        services.AddScoped<IJobInsightRepository, JobInsightRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // IA de la plataforma (Etapa 2, docs/ai-roadmap.md): options +
        // ILlmClient/OllamaLlmClient compartidos en BuildingBlocks.
        services.AddPlatformAi(configuration);

        services.AddHealthChecks().AddPlatformDatabaseCheck(connectionString);

        return services;
    }
}