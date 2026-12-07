using System.Text.Json;
using BuildingBlocks.Application.Abstractions.AI;
using JobService.Application.Features.Jobs.Common;
using JobService.Application.Features.Jobs.GetJobs;
using JobService.Domain.Entities;
using JobService.Domain.Repositories;
using MediatR;

namespace JobService.Application.Features.Jobs.ExtractJobSkills;

public sealed record ExtractJobSkillsCommand(Guid JobId)
    : IRequest<JobResponse?>;

/// <summary>
/// Extrae las skills requeridas de una vacante con IA (Etapa 2,
/// docs/ai-roadmap.md) y las persiste en el campo estructurado que usa
/// el matching. Sanitización: trim, distinct case-insensitive, no vacías,
/// tope 20.
/// </summary>
public sealed class ExtractJobSkillsHandler
    : IRequestHandler<ExtractJobSkillsCommand, JobResponse?>
{
    private const string SystemPrompt =
        "Eres un asistente de reclutamiento técnico. Extraes habilidades técnicas de vacantes " +
        "y devuelves SOLO JSON válido (sin markdown) con UNA clave: skills (array de strings, " +
        "cada una una habilidad concreta y corta, p.ej. '.NET', 'PostgreSQL', 'Docker', " +
        "'Pruebas unitarias'). Máximo 20 skills.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IJobRepository _jobs;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILlmClient _llm;
    private readonly AiOptions _options;

    public ExtractJobSkillsHandler(
        IJobRepository jobs,
        IUnitOfWork unitOfWork,
        ILlmClient llm,
        AiOptions options)
    {
        _jobs = jobs;
        _unitOfWork = unitOfWork;
        _llm = llm;
        _options = options;
    }

    public async Task<JobResponse?> Handle(
        ExtractJobSkillsCommand request,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
            throw new InvalidOperationException(
                "La IA no está habilitada. Actívala con Ai:Enabled=true (ver docs/ai-roadmap.md).");

        var job = await _jobs.GetByIdAsync(request.JobId, cancellationToken);

        if (job is null)
            return null;

        var userPrompt =
            $"Vacante: {job.Title}\n" +
            $"Departamento: {job.Department}\n" +
            $"Descripción:\n{job.Description}";

        var raw = await _llm.CompleteAsync(SystemPrompt, userPrompt,
            task: AiTask.SkillsExtraction, cancellationToken);

        var skills = ParseAndSanitize(raw);

        job.SetSkills(skills);

        await _jobs.UpdateAsync(job, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return job.ToResponse();
    }

    private static List<string> ParseAndSanitize(string raw)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<SkillsPayload>(raw, Json);

            return (payload?.Skills ?? [])
                .Select(s => s.Trim())
                .Where(s => s.Length > 0 && s.Length <= 50)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(20)
                .ToList();
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"El LLM devolvió JSON inválido: {ex.Message}. Intenta de nuevo.", ex);
        }
    }

    private sealed record SkillsPayload(string[]? Skills);
}
