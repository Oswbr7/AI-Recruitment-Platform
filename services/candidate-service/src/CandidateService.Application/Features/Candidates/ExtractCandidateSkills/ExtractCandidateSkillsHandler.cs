using System.Text.Json;
using BuildingBlocks.Application.Abstractions.AI;
using CandidateService.Application.Features.Candidates.Common;
using CandidateService.Application.Features.Candidates.GetCandidates;
using CandidateService.Domain.Entities;
using CandidateService.Domain.Repositories;
using MediatR;

namespace CandidateService.Application.Features.Candidates.ExtractCandidateSkills;

public sealed record ExtractCandidateSkillsCommand(Guid CandidateId)
    : IRequest<CandidateResponse?>;

/// <summary>
/// Extrae las skills del candidato con IA (Etapa 2, docs/ai-roadmap.md)
/// desde headline/summary/experiencia y las persiste en el campo que usa
/// el matching. Sanitización: trim, distinct case-insensitive, no vacías,
/// tope 20.
/// </summary>
public sealed class ExtractCandidateSkillsHandler
    : IRequestHandler<ExtractCandidateSkillsCommand, CandidateResponse?>
{
    private const string SystemPrompt =
        "Eres un asistente de reclutamiento técnico. Extraes habilidades técnicas de perfiles " +
        "de candidatos y devuelves SOLO JSON válido (sin markdown) con UNA clave: skills " +
        "(array de strings, cada una una habilidad concreta y corta, p.ej. '.NET', " +
        "'PostgreSQL', 'Docker', 'Pruebas unitarias'). Máximo 20 skills.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ICandidateRepository _candidates;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILlmClient _llm;
    private readonly AiOptions _options;

    public ExtractCandidateSkillsHandler(
        ICandidateRepository candidates,
        IUnitOfWork unitOfWork,
        ILlmClient llm,
        AiOptions options)
    {
        _candidates = candidates;
        _unitOfWork = unitOfWork;
        _llm = llm;
        _options = options;
    }

    public async Task<CandidateResponse?> Handle(
        ExtractCandidateSkillsCommand request,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
            throw new InvalidOperationException(
                "La IA no está habilitada. Actívala con Ai:Enabled=true (ver docs/ai-roadmap.md).");

        var candidate = await _candidates.GetByIdAsync(request.CandidateId, cancellationToken);

        if (candidate is null)
            return null;

        var userPrompt =
            $"Candidato: {candidate.FirstName} {candidate.LastName}\n" +
            $"Headline: {candidate.Headline}\n" +
            $"Posición actual: {candidate.CurrentPosition}\n" +
            $"Años de experiencia: {candidate.YearsOfExperience}\n" +
            $"Resumen:\n{candidate.Summary}";

        var raw = await _llm.CompleteAsync(SystemPrompt, userPrompt,
            task: AiTask.SkillsExtraction, cancellationToken);

        var skills = ParseAndSanitize(raw);

        candidate.SetSkills(skills);

        await _candidates.UpdateAsync(candidate, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return candidate.ToResponse();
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
