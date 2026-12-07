using System.Diagnostics.Metrics;

namespace BuildingBlocks.Application.Observability;

/// <summary>
/// Métricas de negocio de la plataforma (OpenTelemetry). Los instrumentos
/// viven en UN solo Meter compartido: el recurso OTel (service.name) ya
/// distingue qué servicio las emite, y Prometheus las ve como
/// "applications_submitted_total" (el exporter añade el sufijo a los
/// counters). Se resuelve por DI (IMeterFactory del SDK) y se inyecta en
/// los handlers que quieren contar eventos de dominio.
/// </summary>
public sealed class BusinessMetrics
{
    public const string MeterName = "AIRecruitment.Business";

    private readonly Counter<long> _applicationsSubmitted;
    private readonly Counter<long> _applicationTransitions;
    private readonly Counter<long> _interviewsCompleted;
    private readonly Counter<long> _llmCompletions;

    public BusinessMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);

        _applicationsSubmitted = meter.CreateCounter<long>(
            "applications.submitted",
            description: "Job applications submitted by candidates.");

        _applicationTransitions = meter.CreateCounter<long>(
            "applications.transitions",
            description: "Job application pipeline transitions.");

        _interviewsCompleted = meter.CreateCounter<long>(
            "interviews.completed",
            description: "Interviews completed with feedback.");

        _llmCompletions = meter.CreateCounter<long>(
            "llm.completions",
            description: "LLM completions executed against Ollama (task and resolved model as tags).");
    }

    public void ApplicationSubmitted() => _applicationsSubmitted.Add(1);

    public void ApplicationTransitioned(string toStatus) =>
        _applicationTransitions.Add(1, new KeyValuePair<string, object?>("to_status", toStatus));

    public void InterviewCompleted() => _interviewsCompleted.Add(1);

    /// <summary>
    /// <paramref name="model"/> es el modelo RESUELTO (post-routing por
    /// tarea) — el primer paso del logging de costos del gateway.
    /// </summary>
    public void LlmCompleted(string task, string model) =>
        _llmCompletions.Add(
            1,
            new KeyValuePair<string, object?>("task", task),
            new KeyValuePair<string, object?>("model", model));
}
