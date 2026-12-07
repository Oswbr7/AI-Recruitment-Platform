using System.Text.Json;
using BuildingBlocks.Application.Abstractions.AI;
using BuildingBlocks.Application.Abstractions.Storage;
using CandidateService.Application.Abstractions.Documents;
using CandidateService.Application.Features.Candidates.Common;
using CandidateService.Application.Features.Candidates.GetCandidates;
using CandidateService.Domain.Repositories;
using MediatR;

namespace CandidateService.Application.Features.Candidates.ParseCv;

public sealed record ParseCvCommand(Guid CandidateId)
    : IRequest<CandidateResponse?>;

/// <summary>
/// La IA lee el CV del candidato y estructura su perfil (Etapa 3,
/// docs/ai-roadmap.md): headline, summary, experiencia y skills. Nombre y
/// email NO se tocan (identidad controlada por el usuario). El texto del CV
/// se trunca para caber en el contexto del modelo local.
/// </summary>
public sealed class ParseCvHandler
    : IRequestHandler<ParseCvCommand, CandidateResponse?>
{
    private const int MaxCvCharsForPrompt = 6000;

    private const string SystemPrompt =
        "Eres un asistente de reclutamiento técnico. Lees el texto de un CV y devuelves SOLO " +
        "JSON válido (sin markdown) con EXACTAMENTE estas claves: " +
        "headline (string: título profesional corto, p.ej. 'Backend Developer .NET'), " +
        "summary (string: resumen profesional en 2-3 frases), " +
        "yearsOfExperience (number o null: años totales de experiencia), " +
        "skills (array de strings: habilidades técnicas concretas y cortas, máximo 20).";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ICandidateRepository _candidates;
    private readonly IFileStorage _storage;
    private readonly ICvTextExtractor _extractor;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILlmClient _llm;
    private readonly AiOptions _options;

    public ParseCvHandler(
        ICandidateRepository candidates,
        IFileStorage storage,
        ICvTextExtractor extractor,
        IUnitOfWork unitOfWork,
        ILlmClient llm,
        AiOptions options)
    {
        _candidates = candidates;
        _storage = storage;
        _extractor = extractor;
        _unitOfWork = unitOfWork;
        _llm = llm;
        _options = options;
    }

    public async Task<CandidateResponse?> Handle(
        ParseCvCommand request,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
            throw new InvalidOperationException(
                "La IA no está habilitada. Actívala con Ai:Enabled=true (ver docs/ai-roadmap.md).");

        var candidate = await _candidates.GetByIdAsync(request.CandidateId, cancellationToken);

        if (candidate is null)
            return null;

        if (candidate.CvStorageKey is null || candidate.CvContentType is null)
            throw new InvalidOperationException(
                "El candidato no tiene CV adjunto. Sube uno primero con POST /api/candidates/{id}/cv.");

        await using var cvStream = await _storage.OpenReadAsync(
            candidate.CvStorageKey,
            cancellationToken)
            ?? throw new InvalidOperationException(
                "El archivo del CV ya no existe en el almacenamiento.");

        var text = await _extractor.ExtractAsync(cvStream, candidate.CvContentType, cancellationToken);

        if (string.IsNullOrWhiteSpace(text))
            throw new InvalidOperationException(
                "No se pudo extraer texto del CV (¿escaneado como imagen?).");

        if (text.Length > MaxCvCharsForPrompt)
            text = text[..MaxCvCharsForPrompt];

        var raw = await _llm.CompleteAsync(SystemPrompt, $"CV:\n{text}",
            task: AiTask.CvParsing, cancellationToken);

        var payload = ParsePayload(raw);

        candidate.ApplyCvProfile(
            payload.Headline,
            payload.Summary,
            payload.YearsOfExperience,
            SanitizeSkills(payload.Skills));

        await _candidates.UpdateAsync(candidate, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return candidate.ToResponse();
    }

    private static CvProfilePayload ParsePayload(string raw)
    {
        try
        {
            return JsonSerializer.Deserialize<CvProfilePayload>(raw, Json)
                ?? new CvProfilePayload(null, null, null, null);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"El LLM devolvió JSON inválido: {ex.Message}. Intenta de nuevo.", ex);
        }
    }

    private static List<string> SanitizeSkills(string[]? skills)
    {
        return (skills ?? [])
            .Select(s => s.Trim())
            .Where(s => s.Length > 0 && s.Length <= 50)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(20)
            .ToList();
    }

    private sealed record CvProfilePayload(
        string? Headline,
        string? Summary,
        int? YearsOfExperience,
        string[]? Skills);
}
