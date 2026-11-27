using AiService.Application.Abstractions.Search;
using AiService.Infrastructure.Persistence;
using AiService.Infrastructure.Persistence.Repositories;
using AiService.Infrastructure.Services;
using BuildingBlocks.Application.Abstractions.AI;
using BuildingBlocks.Infrastructure.Health;
using BuildingBlocks.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AiService.Infrastructure;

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

        services.AddDbContext<AiServiceDbContext>(options =>
        {
            // UseVector: habilita el tipo vector de pgvector en Npgsql (E5).
            options.UseNpgsql(connectionString, npgsql => npgsql.UseVector());
        });

        services.AddScoped<ISearchRepository, SearchRepository>();
        services.AddScoped<AiService.Domain.Repositories.IUnitOfWork, UnitOfWork>();

        // IA de la plataforma (chat + embeddings comparten AiOptions/BaseUrl).
        services.AddPlatformAi(configuration);

        services.AddHttpClient<IEmbeddingClient, OllamaEmbeddingClient>()
            .ConfigureHttpClient((serviceProvider, client) =>
            {
                var ai = serviceProvider.GetRequiredService<IOptions<AiOptions>>().Value;
                client.BaseAddress = new Uri(ai.BaseUrl);
            });

        services.AddHealthChecks().AddPlatformDatabaseCheck(connectionString);

        return services;
    }
}
