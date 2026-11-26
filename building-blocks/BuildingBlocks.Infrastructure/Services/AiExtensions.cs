using BuildingBlocks.Application.Abstractions.AI;
using BuildingBlocks.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.Infrastructure.Services;

/// <summary>
/// Registra el cimiento de IA de la plataforma (Etapa 2, docs/ai-roadmap.md):
/// AiOptions validadas fail-fast + ILlmClient como typed HttpClient contra
/// Ollama. Cada servicio que use IA llama a esto en su AddInfrastructure —
/// la lógica LLM vive UNA vez, no copiada por servicio.
/// </summary>
public static class AiExtensions
{
    public static IServiceCollection AddPlatformAi(
        this IServiceCollection services,
        IConfiguration configuration)
    {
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

        return services;
    }
}
