using System.Diagnostics.Metrics;
using BuildingBlocks.Application.Observability;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlocks.Tests.Observability;

/// <summary>
/// BusinessMetrics: los counters se emiten con los tags correctos (observados
/// con MeterListener — assert de incrementos reales, no solo resolución DI).
/// </summary>
public class BusinessMetricsTests
{
    [Fact]
    public void Emissions_IncrementCountersWithTags()
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        services.AddSingleton<BusinessMetrics>();
        using var provider = services.BuildServiceProvider();

        var metrics = provider.GetRequiredService<BusinessMetrics>();

        var observed = new Dictionary<string, long>();
        var observedTags = new Dictionary<string, KeyValuePair<string, object?>[]>();

        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, l) =>
        {
            if (instrument.Meter.Name == BusinessMetrics.MeterName)
                l.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>((instrument, measurement, tags, _) =>
        {
            observed[instrument.Name] = observed.GetValueOrDefault(instrument.Name) + measurement;
            observedTags[instrument.Name] = tags.ToArray();
        });
        listener.Start();

        metrics.ApplicationSubmitted();
        metrics.ApplicationTransitioned("Offered");
        metrics.InterviewCompleted();
        metrics.LlmCompleted("JobInsights", "llama3.2");

        Assert.Equal(1, observed["applications.submitted"]);
        Assert.Equal(1, observed["applications.transitions"]);
        Assert.Equal(1, observed["interviews.completed"]);
        Assert.Equal(1, observed["llm.completions"]);

        Assert.Contains(observedTags["applications.transitions"],
            t => t.Key == "to_status" && (string?)t.Value == "Offered");
        Assert.Contains(observedTags["llm.completions"],
            t => t.Key == "task" && (string?)t.Value == "JobInsights");
        Assert.Contains(observedTags["llm.completions"],
            t => t.Key == "model" && (string?)t.Value == "llama3.2");
    }
}
