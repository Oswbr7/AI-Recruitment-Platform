using BuildingBlocks.Infrastructure.Observability;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace BuildingBlocks.Tests.Observability;

/// <summary>
/// AddPlatformObservability (OpenTelemetry + Prometheus): el pipeline se
/// registra con y sin OtlpEndpoint (sin endpoint no hay exporter OTLP —
/// cero costo de red), y los providers son resolubles del contenedor.
/// </summary>
public class ObservabilityExtensionsTests
{
    private static IConfiguration Config(string? otlpEndpoint = null) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Observability:OtlpEndpoint"] = otlpEndpoint,
            })
            .Build();

    [Fact]
    public void AddPlatformObservability_WithoutOtlp_ResolvesProviders()
    {
        var services = new ServiceCollection();
        services.AddPlatformObservability(Config(), "test-service");

        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetService<TracerProvider>());
        Assert.NotNull(provider.GetService<MeterProvider>());
    }

    [Fact]
    public void AddPlatformObservability_WithOtlp_Registers()
    {
        var services = new ServiceCollection();
        services.AddPlatformObservability(Config("http://localhost:4317"), "test-service");

        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetService<TracerProvider>());
    }

    [Fact]
    public void AddPlatformObservability_PrometheusDisabled_StillResolves()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Observability:PrometheusEnabled"] = "false",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddPlatformObservability(configuration, "test-service");

        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetService<MeterProvider>());
    }
}
