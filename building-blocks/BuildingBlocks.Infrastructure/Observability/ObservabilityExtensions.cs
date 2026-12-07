using BuildingBlocks.Application.Observability;
using BuildingBlocks.Infrastructure.Configuration;
using BuildingBlocks.Infrastructure.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace BuildingBlocks.Infrastructure.Observability;

/// <summary>
/// Observabilidad compartida (OpenTelemetry):
///  - Métricas: instrumentación ASP.NET Core + HttpClient, expuestas en
///    /metrics para Prometheus (ver MapPrometheusScrapingEndpoint en
///    UsePlatformInfrastructure).
///  - Trazas: instrumentación ASP.NET Core + HttpClient; se exportan por OTLP
///    SOLO si Observability:OtlpEndpoint está configurado (sin collector no
///    hay exporter — cero overhead de red).
/// El serviceName identifica al servicio en las trazas/métricas.
/// </summary>
public static class ObservabilityExtensions
{
    public static IServiceCollection AddPlatformObservability(
        this IServiceCollection services,
        IConfiguration configuration,
        string serviceName)
    {
        services.AddValidatedOptions<ObservabilityOptions>(configuration, ObservabilityOptions.SectionName);

        var options = configuration
            .GetSection(ObservabilityOptions.SectionName)
            .Get<ObservabilityOptions>() ?? new ObservabilityOptions();

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation();

                if (options.PrometheusEnabled)
                    metrics.AddPrometheusExporter();
            })
            .WithTracing(tracing =>
            {
                tracing
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation();

                if (!string.IsNullOrWhiteSpace(options.OtlpEndpoint))
                    tracing.AddOtlpExporter(exporter =>
                        exporter.Endpoint = new Uri(options.OtlpEndpoint));
            });

        // Métricas de negocio: resuelven su Meter vía el IMeterFactory que
        // registra AddOpenTelemetry arriba.
        services.AddSingleton<BusinessMetrics>();

        return services;
    }
}
