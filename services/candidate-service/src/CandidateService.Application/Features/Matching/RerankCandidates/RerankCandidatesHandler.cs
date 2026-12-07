using System.Text.Json;
using BuildingBlocks.Application.Abstractions.AI;
using CandidateService.Domain.Entities;
using CandidateService.Domain.Repositories;
using MediatR;

namespace CandidateService.Application.Features.Matching.RerankCandidates;

/// <summary>
/// Re-ranking de matching con IA (Etapa 4, docs/ai-roadmap.md). El cliente
/// envía los datos de la vacante (ya los tiene) y los ids del top-N del
/// ranking DETERMINÍSTICO; el backend carga los perfiles reales, pide al
/// LLM un orden con razones, y devuelve el resultado — la UI lo compara
/// contra el baseline. Los ids desconocidos para el LLM se filtran y los
/// candidatos que el LLM omitió se agregan al final (nunca se pierden).
/// </summary>
public sealed record RerankCandidatesCommand(
    RerankJobInfo Job,
    List<Guid> CandidateIds
) : IRequest<RerankResult?>;

public sealed record RerankJobInfo(
    string Title,
    string? Description,
    string? ExperienceLevel,
    string? Location,
    string? RemoteType,
    List<string> Skills);

public sealed record RerankResult(
    List<RerankedCandidate> Items,
    string Model);

public sealed record RerankedCandidate(
    Guid CandidateId,
    string FullName,
    string? Headline,
    int AiRank,
    int? AiScore,
    string? Reason);

public sealed class RerankCandidatesHandler
    : IRequestHandler<RerankCandidatesCommand, RerankResult?>
{
    private const int MaxCandidates = 10;
    private const int MaxSummaryChars = 150;

    private const string SystemPrompt =
        "Eres un asistente de reclutamiento técnico experto. Recibes una vacante y varios " +
        "candidatos, y devuelves SOLO JSON válido (sin markdown) con UN solo objeto que tiene " +
        "UNA única clave: \"ranking\", cuyo valor es UN array ordenado de MEJOR a PEOR fit. " +
        "NO repitas la clave ranking: un solo array con TODOS los candidatos dentro. " +
        "Cada elemento del array: " +
        "{candidateId (string, el id exacto recibido), score (number 0-100), " +
        "reason (string corta en español: por qué ese fit)}. " +
        "Incluye TODOS los candidatos recibidos, cada uno una sola vez.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ICandidateRepository _candidates;
    private readonly ILlmClient _llm;
    private readonly AiOptions _options;

    public RerankCandidatesHandler(
        ICandidateRepository candidates,
        ILlmClient llm,
        AiOptions options)
    {
        _candidates = candidates;
        _llm = llm;
        _options = options;
    }

    public async Task<RerankResult?> Handle(
        RerankCandidatesCommand request,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
            throw new InvalidOperationException(
                "La IA no está habilitada. Actívala con Ai:Enabled=true (ver docs/ai-roadmap.md).");

        var ids = request.CandidateIds.Distinct().Take(MaxCandidates).ToList();

        if (ids.Count == 0)
            throw new InvalidOperationException(
                "Se requiere al menos un candidato para re-rankear (máximo 10).");

        var candidates = await _candidates.GetByIdsAsync(ids, cancellationToken);

        if (candidates.Count == 0)
            return null;

        var userPrompt = BuildPrompt(request.Job, candidates);

        var raw = await _llm.CompleteAsync(SystemPrompt, userPrompt,
            task: AiTask.MatchingRerank, cancellationToken);

        var ranking = ParseAndSanitize(raw, candidates);

        return new RerankResult(ranking, _options.Model);
    }

    private static string BuildPrompt(RerankJobInfo job, List<Candidate> candidates)
    {
        var builder = new System.Text.StringBuilder();

        builder.AppendLine($"VACANTE: {job.Title}");
        if (!string.IsNullOrWhiteSpace(job.Description))
            builder.AppendLine($"Descripción: {Truncate(job.Description, 500)}");
        if (job.Skills.Count > 0)
            builder.AppendLine($"Skills requeridas: {string.Join(", ", job.Skills)}");
        if (!string.IsNullOrWhiteSpace(job.ExperienceLevel))
            builder.AppendLine($"Nivel: {job.ExperienceLevel}");
        if (!string.IsNullOrWhiteSpace(job.Location))
            builder.AppendLine($"Ubicación: {job.Location} ({job.RemoteType ?? "?"})");

        builder.AppendLine();
        builder.AppendLine("CANDIDATOS:");

        foreach (var c in candidates)
        {
            builder.AppendLine($"- id: {c.Id}");
            builder.AppendLine($"  nombre: {c.FirstName} {c.LastName}");
            if (!string.IsNullOrWhiteSpace(c.Headline))
                builder.AppendLine($"  headline: {c.Headline}");
            if (c.YearsOfExperience.HasValue)
                builder.AppendLine($"  experiencia: {c.YearsOfExperience} años");
            if (c.Skills.Count > 0)
                builder.AppendLine($"  skills: {string.Join(", ", c.Skills.Take(10))}");
            if (!string.IsNullOrWhiteSpace(c.Summary))
                builder.AppendLine($"  resumen: {Truncate(c.Summary, MaxSummaryChars)}");
        }

        return builder.ToString();
    }

    private static List<RerankedCandidate> ParseAndSanitize(
        string raw,
        List<Candidate> candidates)
    {
        RankingPayload payload;
        try
        {
            payload = JsonSerializer.Deserialize<RankingPayload>(raw, Json)
                ?? new RankingPayload(null);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"El LLM devolvió JSON inválido: {ex.Message}. Intenta de nuevo.", ex);
        }

        var byId = candidates.ToDictionary(c => c.Id);
        var result = new List<RerankedCandidate>();
        var seen = new HashSet<Guid>();
        var rank = 1;

        foreach (var entry in payload.Ranking ?? [])
        {
            if (!Guid.TryParse(entry.CandidateId, out var id))
                continue;

            if (!byId.TryGetValue(id, out var candidate) || !seen.Add(id))
                continue;

            result.Add(new RerankedCandidate(
                candidate.Id,
                $"{candidate.FirstName} {candidate.LastName}",
                candidate.Headline,
                rank++,
                entry.Score is >= 0 and <= 100 ? entry.Score : null,
                string.IsNullOrWhiteSpace(entry.Reason) ? null : entry.Reason.Trim()));
        }

        // Los que el LLM omitió van al final: nunca se pierde un candidato.
        foreach (var candidate in candidates.Where(c => !seen.Contains(c.Id)))
        {
            result.Add(new RerankedCandidate(
                candidate.Id,
                $"{candidate.FirstName} {candidate.LastName}",
                candidate.Headline,
                rank++,
                null,
                "Sin evaluación de la IA."));
        }

        return result;
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max];

    private sealed record RankingPayload(List<RankingEntry>? Ranking);

    private sealed record RankingEntry(
        string? CandidateId,
        int? Score,
        string? Reason);
}
