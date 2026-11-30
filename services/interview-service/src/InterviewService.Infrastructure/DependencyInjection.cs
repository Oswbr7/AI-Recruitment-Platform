using BuildingBlocks.Infrastructure.Health;
using BuildingBlocks.Infrastructure.Services;
using InterviewService.Domain.Repositories;
using InterviewService.Infrastructure.Persistence;
using InterviewService.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewService.Infrastructure;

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

        services.AddScoped<IInterviewRepository, InterviewRepository>();
        services.AddScoped<IInterviewFeedbackRepository, InterviewFeedbackRepository>();
        services.AddScoped<IInterviewQuestionSetRepository, InterviewQuestionSetRepository>();
        services.AddScoped<ICandidateFeedbackSummaryRepository, CandidateFeedbackSummaryRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // IA de la plataforma (E5+, docs/ai-roadmap.md): tercer servicio con
        // el cimiento — generador de preguntas y resumen de feedback.
        services.AddPlatformAi(configuration);

        services.AddHealthChecks().AddPlatformDatabaseCheck(connectionString);

        return services;
    }
}
