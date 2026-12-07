using System.Text.Json;
using BuildingBlocks.Application.Abstractions.AI;
using InterviewService.Domain.Entities;
using InterviewService.Domain.Enums;
using InterviewService.Domain.Repositories;
using MediatR;

namespace InterviewService.Application.Features.Interviews.GenerateFeedbackSummary;

/// <summary>
/// Resumen de feedback del candidato con IA (E5+, docs/ai-roadmap.md):
/// agrega TODOS los feedbacks del candidato (scores + comments +
/// recommendations a través de sus entrevistas) en un resumen ejecutivo con
/// fortalezas, preocupaciones y recomendación global. La vista que un
/// hiring manager usa para decidir. Cache regenerable por candidato.
/// </summary>
public sealed record GenerateFeedbackSummaryCommand(Guid CandidateId)
    : IRequest<FeedbackSummaryResponse?>;

public sealed record FeedbackSummaryResponse(
    Guid CandidateId,
    string Summary,
    List<string> Strengths,
    List<string> Concerns,
    string OverallRecommendation,
    int FeedbackCount,
    string Model,
    DateTime CreatedAt);

public sealed class GenerateFeedbackSummaryHandler
    : IRequestHandler<GenerateFeedbackSummaryCommand, FeedbackSummaryResponse?>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private const string SystemPrompt =
        "Eres un asistente de reclutamiento técnico experto. Recibes TODOS los feedbacks de " +
        "entrevistas de un candidato (scores 1-5, comentarios y recomendaciones de entrevistadores) " +
        "y devuelves SOLO JSON válido (sin markdown) con EXACTAMENTE estas claves: " +
        "summary (string: resumen ejecutivo del candidato en 2-4 frases), " +
        "strengths (array de strings: fortalezas consistentes detectadas), " +
        "concerns (array de strings: preocupaciones o áreas de riesgo, puede ser vacío), " +
        "overallRecommendation (string: exactamente una de StrongHire, Hire, Neutral, NoHire, StrongNoHire). " +
        "Basa la recomendación en el conjunto completo de evidencia, no en un solo feedback.";

    private readonly IInterviewFeedbackRepository _feedbacks;
    private readonly ICandidateFeedbackSummaryRepository _summaries;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILlmClient _llm;
    private readonly AiOptions _options;

    public GenerateFeedbackSummaryHandler(
        IInterviewFeedbackRepository feedbacks,
        ICandidateFeedbackSummaryRepository summaries,
        IUnitOfWork unitOfWork,
        ILlmClient llm,
        AiOptions options)
    {
        _feedbacks = feedbacks;
        _summaries = summaries;
        _unitOfWork = unitOfWork;
        _llm = llm;
        _options = options;
    }

    public async Task<FeedbackSummaryResponse?> Handle(
        GenerateFeedbackSummaryCommand request,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
            throw new InvalidOperationException(
                "La IA no está habilitada. Actívala con Ai:Enabled=true (ver docs/ai-roadmap.md).");

        var feedbacks = await _feedbacks.GetByCandidateIdAsync(
            request.CandidateId,
            cancellationToken);

        if (feedbacks.Count == 0)
            throw new InvalidOperationException(
                "El candidato no tiene feedbacks de entrevistas todavía.");

        var userPrompt = BuildPrompt(feedbacks);

        var raw = await _llm.CompleteAsync(SystemPrompt, userPrompt,
            task: AiTask.FeedbackSummary, cancellationToken);

        var payload = ParsePayload(raw);

        var recommendation = NormalizeRecommendation(payload.OverallRecommendation);

        var existing = await _summaries.GetByCandidateIdAsync(
            request.CandidateId,
            cancellationToken);
        if (existing is not null)
            await _summaries.DeleteAsync(existing, cancellationToken);

        var summary = CandidateFeedbackSummary.Create(
            request.CandidateId,
            payload.Summary!.Trim(),
            JsonSerializer.Serialize(SanitizeList(payload.Strengths), Json),
            JsonSerializer.Serialize(SanitizeList(payload.Concerns), Json),
            recommendation.ToString(),
            feedbacks.Count,
            _options.Model);

        await _summaries.AddAsync(summary, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new FeedbackSummaryResponse(
            summary.CandidateId,
            summary.Summary,
            SanitizeList(payload.Strengths),
            SanitizeList(payload.Concerns),
            recommendation.ToString(),
            feedbacks.Count,
            _options.Model,
            summary.CreatedAt);
    }

    private static string BuildPrompt(List<InterviewFeedback> feedbacks)
    {
        var builder = new System.Text.StringBuilder();

        builder.AppendLine($"FEEDBACKS DEL CANDIDATO ({feedbacks.Count} entrevistas):");

        foreach (var feedback in feedbacks)
        {
            builder.AppendLine();
            builder.AppendLine($"- Recomendación del entrevistador: {feedback.Recommendation}");
            builder.AppendLine(
                $"  Scores (1-5): técnica {feedback.TechnicalScore}, " +
                $"comunicación {feedback.CommunicationScore}, " +
                $"resolución de problemas {feedback.ProblemSolvingScore}, " +
                $"culture fit {feedback.CultureFitScore}");
            if (!string.IsNullOrWhiteSpace(feedback.Comments))
                builder.AppendLine($"  Comentarios: {feedback.Comments}");
        }

        return builder.ToString();
    }

    private static FeedbackPayload ParsePayload(string raw)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<FeedbackPayload>(raw, Json);

            if (payload is null || string.IsNullOrWhiteSpace(payload.Summary))
                throw new InvalidOperationException(
                    "El LLM devolvió JSON sin 'summary'. Intenta regenerar.");

            return payload;
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"El LLM devolvió JSON inválido: {ex.Message}. Intenta regenerar.", ex);
        }
    }

    private static Recommendation NormalizeRecommendation(string? value)
    {
        if (value is not null &&
            Enum.TryParse<Recommendation>(value.Trim(), ignoreCase: true, out var parsed))
        {
            return parsed;
        }

        return Recommendation.Neutral;
    }

    private static List<string> SanitizeList(string[]? items)
    {
        return (items ?? [])
            .Select(x => x.Trim())
            .Where(x => x.Length > 0)
            .Take(10)
            .ToList();
    }

    private sealed record FeedbackPayload(
        string? Summary,
        string[]? Strengths,
        string[]? Concerns,
        string? OverallRecommendation);
}
