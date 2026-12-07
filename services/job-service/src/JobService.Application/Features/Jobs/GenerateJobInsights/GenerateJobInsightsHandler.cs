using System.Text.Json;
using BuildingBlocks.Application.Abstractions.AI;
using JobService.Application.Features.Jobs.GetJobInsights;
using JobService.Domain.Entities;
using JobService.Domain.Repositories;
using MediatR;

namespace JobService.Application.Features.Jobs.GenerateJobInsights;

public sealed class GenerateJobInsightsHandler
    : IRequestHandler<GenerateJobInsightsCommand, JobInsightResponse?>
{
    // El prompt es código: vive aquí, versionado, documentado en el worklog.
    // "SOLO JSON válido" + schema exacto: el contrato que el parser exige.
    private const string SystemPrompt =
        "Eres un asistente de reclutamiento técnico experto. Analizas vacantes y devuelves " +
        "SOLO JSON válido (sin markdown, sin texto adicional) con EXACTAMENTE estas claves: " +
        "summary (string: resumen de la vacante en 2-3 frases), " +
        "requiredSkills (array de strings: habilidades técnicas requeridas), " +
        "seniorityEstimate (string: exactamente uno de EntryLevel, Junior, MidLevel, Senior, Lead, Executive), " +
        "interviewFocus (array de 3-5 strings: temas clave a evaluar en entrevistas).";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IJobRepository _jobs;
    private readonly IJobInsightRepository _insights;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILlmClient _llm;
    private readonly AiOptions _options;

    public GenerateJobInsightsHandler(
        IJobRepository jobs,
        IJobInsightRepository insights,
        IUnitOfWork unitOfWork,
        ILlmClient llm,
        AiOptions options)
    {
        _jobs = jobs;
        _insights = insights;
        _unitOfWork = unitOfWork;
        _llm = llm;
        _options = options;
    }

    public async Task<JobInsightResponse?> Handle(
        GenerateJobInsightsCommand request,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
            throw new InvalidOperationException(
                "La IA no está habilitada. Actívala con Ai:Enabled=true y un Ollama corriendo en Ai:BaseUrl (ver docs/ai-roadmap.md).");

        var job = await _jobs.GetByIdAsync(request.JobId, cancellationToken);

        if (job is null)
            return null;

        var userPrompt =
            $"Vacante: {job.Title}\n" +
            $"Departamento: {job.Department}\n" +
            $"Ubicación: {job.Location}\n" +
            $"Nivel requerido: {job.ExperienceLevel}\n" +
            $"Descripción:\n{job.Description}";

        var raw = await _llm.CompleteAsync(SystemPrompt, userPrompt,
            task: AiTask.JobInsights, cancellationToken);

        var payload = ParsePayload(raw);

        var existing = await _insights.GetByJobIdAsync(job.Id, cancellationToken);
        if (existing is not null)
            await _insights.DeleteAsync(existing, cancellationToken);

        var insight = JobInsight.Create(
            job.Id,
            payload.Summary,
            JsonSerializer.Serialize(payload.RequiredSkills ?? [], Json),
            payload.SeniorityEstimate ?? string.Empty,
            JsonSerializer.Serialize(payload.InterviewFocus ?? [], Json),
            _options.Model);

        await _insights.AddAsync(insight, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return insight.ToResponse();
    }

    private static LlmInsightPayload ParsePayload(string raw)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<LlmInsightPayload>(raw, Json);

            if (payload is null || string.IsNullOrWhiteSpace(payload.Summary))
                throw new InvalidOperationException("El LLM devolvió JSON sin 'summary'.");

            return payload;
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"El LLM devolvió JSON inválido: {ex.Message}. Intenta regenerar.", ex);
        }
    }

    private sealed record LlmInsightPayload(
        string? Summary,
        string[]? RequiredSkills,
        string? SeniorityEstimate,
        string[]? InterviewFocus);
}
