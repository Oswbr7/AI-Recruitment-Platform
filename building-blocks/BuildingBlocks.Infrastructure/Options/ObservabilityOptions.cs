namespace BuildingBlocks.Infrastructure.Options;

/// <summary>
/// Observabilidad (OpenTelemetry). Métricas Prometheus se exponen siempre en
/// /metrics (PrometheusEnabled); las trazas solo se exportan si hay un
/// collector OTLP configurado (OtlpEndpoint — null = sin exporter, costo cero).
/// </summary>
public sealed class ObservabilityOptions
{
    public const string SectionName = "Observability";

    /// <summary>Endpoint OTLP (p.ej. http://localhost:4317). Null = no exportar trazas.</summary>
    public string? OtlpEndpoint { get; init; }

    /// <summary>Expone el endpoint /metrics para scraping de Prometheus.</summary>
    public bool PrometheusEnabled { get; init; } = true;
}
