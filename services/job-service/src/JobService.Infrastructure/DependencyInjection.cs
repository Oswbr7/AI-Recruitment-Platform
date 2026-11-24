using BuildingBlocks.Infrastructure.Configuration;
using BuildingBlocks.Infrastructure.Health;
using JobService.Application.Abstractions.AI;
using JobService.Domain.Repositories;
using JobService.Infrastructure.Persistence;
using JobService.Infrastructure.Persistence.Repositories;
using JobService.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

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

        // IA (Etapa 1, docs/ai-roadmap.md): options validadas fail-fast +
        // cliente LLM como typed HttpClient. El Enabled=false por defecto
        // deja todo el sistema funcional sin Ollama instalado.
        services.AddValidatedOptions<AiOptions>(configuration, AiOptions.SectionName);

        // AiOptions como valor directo: la capa Application no depende de
        // IOptions<T> (Microsoft.Extensions.Options) — Clean Architecture.
        services.AddSingleton(serviceProvider =>
            serviceProvider.GetRequiredService<IOptions<AiOptions>>().Value);

        services.AddHttpClient<ILlmClient, OllamaLlmClient>()
            .ConfigureHttpClient((serviceProvider, client) =>
            {
                var ai = serviceProvider.GetRequiredService<IOptions<AiOptions>>().Value;
                client.BaseAddress = new Uri(ai.BaseUrl);
            });

        services.AddHealthChecks().AddPlatformDatabaseCheck(connectionString);

        return services;
    }
}