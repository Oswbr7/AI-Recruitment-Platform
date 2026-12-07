using System.Text.Json;
using BuildingBlocks.Application.Abstractions.AI;
using InterviewService.Domain.Entities;
using InterviewService.Domain.Repositories;
using MediatR;

namespace InterviewService.Application.Features.Interviews.GenerateQuestions;

/// <summary>
/// Genera preguntas de entrevista personalizadas con IA (E5+,
/// docs/ai-roadmap.md). El backend carga la entrevista real; el cliente
/// envía enriquecimiento opcional (perfil del candidato y vacante que ya
/// tiene cargados — patrón rerank, sin llamadas inter-servicios).
/// Cache regenerable: regenerate reemplaza el set anterior.
/// </summary>
public sealed record GenerateInterviewQuestionsCommand(
    Guid InterviewId,
    string? CandidateHeadline,
    List<string>? CandidateSkills,
    string? JobTitle,
    List<string>? JobSkills
) : IRequest<InterviewQuestionsResponse?>;

public sealed record InterviewQuestionsResponse(
    Guid InterviewId,
    List<InterviewQuestion> Questions,
    string Model,
    DateTime CreatedAt);

public sealed class GenerateInterviewQuestionsHandler
    : IRequestHandler<GenerateInterviewQuestionsCommand, InterviewQuestionsResponse?>
{
    private const int MaxQuestions = 10;

    private static readonly HashSet<string> ValidCategories =
        new(StringComparer.OrdinalIgnoreCase) { "Technical", "Behavioral", "Culture" };

    private static readonly HashSet<string> ValidDifficulties =
        new(StringComparer.OrdinalIgnoreCase) { "Easy", "Medium", "Hard" };

    private const string SystemPrompt =
        "Eres un asistente de reclutamiento técnico experto en entrevistas. Generas preguntas " +
        "de entrevista personalizadas y devuelves SOLO JSON válido (sin markdown) con UNA clave: " +
        "questions (array de máximo 10 objetos). Cada objeto: " +
        "{question (string), category (exactamente una de Technical, Behavioral, Culture), " +
        "difficulty (exactamente una de Easy, Medium, Hard)}. " +
        "Mezcla categorías y dificultades; adapta las preguntas al perfil del candidato y a la vacante.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IInterviewRepository _interviews;
    private readonly IInterviewQuestionSetRepository _questionSets;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILlmClient _llm;
    private readonly AiOptions _options;

    public GenerateInterviewQuestionsHandler(
        IInterviewRepository interviews,
        IInterviewQuestionSetRepository questionSets,
        IUnitOfWork unitOfWork,
        ILlmClient llm,
        AiOptions options)
    {
        _interviews = interviews;
        _questionSets = questionSets;
        _unitOfWork = unitOfWork;
        _llm = llm;
        _options = options;
    }

    public async Task<InterviewQuestionsResponse?> Handle(
        GenerateInterviewQuestionsCommand request,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
            throw new InvalidOperationException(
                "La IA no está habilitada. Actívala con Ai:Enabled=true (ver docs/ai-roadmap.md).");

        var interview = await _interviews.GetByIdAsync(request.InterviewId, cancellationToken);

        if (interview is null)
            return null;

        var userPrompt = BuildPrompt(interview, request);

        var raw = await _llm.CompleteAsync(SystemPrompt, userPrompt,
            task: AiTask.InterviewQuestions, cancellationToken);

        var questions = ParseAndSanitize(raw);

        if (questions.Count == 0)
            throw new InvalidOperationException(
                "El LLM no devolvió preguntas válidas. Intenta regenerar.");

        var existing = await _questionSets.GetByInterviewIdAsync(interview.Id, cancellationToken);
        if (existing is not null)
            await _questionSets.DeleteAsync(existing, cancellationToken);

        var questionSet = InterviewQuestionSet.Create(
            interview.Id,
            JsonSerializer.Serialize(questions, Json),
            _options.Model);

        await _questionSets.AddAsync(questionSet, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new InterviewQuestionsResponse(
            interview.Id,
            questions,
            _options.Model,
            questionSet.CreatedAt);
    }

    private static string BuildPrompt(
        Domain.Entities.Interview interview,
        GenerateInterviewQuestionsCommand request)
    {
        var builder = new System.Text.StringBuilder();

        builder.AppendLine($"ENTREVISTA: {interview.Title}");
        builder.AppendLine($"Tipo: {interview.InterviewType} · Etapa: {interview.InterviewStage} · Duración: {interview.DurationMinutes} min");

        if (!string.IsNullOrWhiteSpace(request.JobTitle))
        {
            builder.AppendLine();
            builder.AppendLine($"VACANTE: {request.JobTitle}");
            if (request.JobSkills is { Count: > 0 })
                builder.AppendLine($"Skills requeridas: {string.Join(", ", request.JobSkills)}");
        }

        if (!string.IsNullOrWhiteSpace(request.CandidateHeadline))
        {
            builder.AppendLine();
            builder.AppendLine($"CANDIDATO: {request.CandidateHeadline}");
            if (request.CandidateSkills is { Count: > 0 })
                builder.AppendLine($"Skills del candidato: {string.Join(", ", request.CandidateSkills.Take(10))}");
        }

        return builder.ToString();
    }

    private static List<InterviewQuestion> ParseAndSanitize(string raw)
    {
        QuestionsPayload payload;
        try
        {
            payload = JsonSerializer.Deserialize<QuestionsPayload>(raw, Json)
                ?? new QuestionsPayload(null);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"El LLM devolvió JSON inválido: {ex.Message}. Intenta regenerar.", ex);
        }

        return (payload.Questions ?? [])
            .Where(q => !string.IsNullOrWhiteSpace(q.Question))
            .Take(MaxQuestions)
            .Select(q => new InterviewQuestion(
                q.Question!.Trim(),
                Normalize(q.Category, ValidCategories, "Technical"),
                Normalize(q.Difficulty, ValidDifficulties, "Medium")))
            .ToList();
    }

    private static string Normalize(
        string? value,
        HashSet<string> valid,
        string fallback)
    {
        if (value is not null)
        {
            var match = valid.FirstOrDefault(v =>
                string.Equals(v, value.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return match;
        }

        return fallback;
    }

    private sealed record QuestionsPayload(List<QuestionEntry>? Questions);

    private sealed record QuestionEntry(
        string? Question,
        string? Category,
        string? Difficulty);
}
