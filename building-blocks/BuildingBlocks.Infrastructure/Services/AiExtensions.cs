using BuildingBlocks.Application.Abstractions.AI;
using BuildingBlocks.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.Infrastructure.Services;

/// <summary>
/// Registra el cimiento de IA de la plataforma: AiOptions validadas
/// fail-fast + ILlmClient. El enrutamiento es CONFIG-DRIVEN
/// (consolidación del gateway, docs/ai-roadmap.md):
///
/// - Con Ai:GatewayUrl → AiServiceLlmClient (HTTP al ai-service, que es el
///   gateway consolidado: un solo punto para modelo, reintentos, costos y
///   fallback de proveedores).
/// - Sin GatewayUrl → OllamaLlmClient (directo a Ollama; modo standalone y
///   el propio ai-service, que nunca se auto-referencia).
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

        services.AddHttpContextAccessor();

        // La elección de implementación se hace al registrar (la config ya
        // está disponible aquí); las options validadas quedan para consumo.
        var ai = configuration.GetSection(AiOptions.SectionName).Get<AiOptions>()
            ?? new AiOptions();

        if (!string.IsNullOrWhiteSpace(ai.GatewayUrl))
        {
            services.AddHttpClient<ILlmClient, AiServiceLlmClient>(client =>
            {
                client.BaseAddress = new Uri(ai.GatewayUrl);
            });
        }
        else
        {
            services.AddHttpClient<ILlmClient, OllamaLlmClient>(client =>
            {
                client.BaseAddress = new Uri(ai.BaseUrl);
            });
        }

        return services;
    }
}
