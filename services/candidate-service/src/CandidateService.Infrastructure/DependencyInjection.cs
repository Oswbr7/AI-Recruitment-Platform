using BuildingBlocks.Infrastructure.Health;
using BuildingBlocks.Infrastructure.Services;
using BuildingBlocks.Infrastructure.Storage;
using CandidateService.Application.Abstractions.Documents;
using CandidateService.Domain.Repositories;
using CandidateService.Infrastructure.Persistence;
using CandidateService.Infrastructure.Persistence.Repositories;
using CandidateService.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CandidateService.Infrastructure;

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

        services.AddScoped<ICandidateRepository, CandidateRepository>();
        services.AddScoped<ICandidateNoteRepository, CandidateNoteRepository>();
        services.AddScoped<IJobApplicationRepository, JobApplicationRepository>();
        services.AddScoped<IOfferRepository, OfferRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // IA de la plataforma (Etapa 2, docs/ai-roadmap.md): extrae skills
        // con el cimiento LLM compartido en BuildingBlocks.
        services.AddPlatformAi(configuration);

        // Almacenamiento de CVs (Etapa 3) + extracción de texto.
        services.AddPlatformStorage(configuration);
        services.AddSingleton<ICvTextExtractor, CvTextExtractor>();

        services.AddHealthChecks().AddPlatformDatabaseCheck(connectionString);

        return services;
    }
}
