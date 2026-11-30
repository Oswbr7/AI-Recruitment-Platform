namespace InterviewService.Domain.Entities;

/// <summary>
/// Set de preguntas de entrevista generado con IA (E5+, docs/ai-roadmap.md).
/// Cache regenerable por entrevista (patrón JobInsight): regenerate
/// reemplaza. Questions se guarda como JSON (texto) — provider-agnóstico.
/// </summary>
public class InterviewQuestionSet
{
    public Guid Id { get; private set; }

    public Guid InterviewId { get; private set; }

    /// <summary>JSON serializado de InterviewQuestion[].</summary>
    public string Questions { get; private set; } = string.Empty;

    public string Model { get; private set; } = string.Empty;

    public DateTime CreatedAt { get; private set; }

    private InterviewQuestionSet() { }

    private InterviewQuestionSet(Guid interviewId, string questions, string model)
    {
        Id = Guid.NewGuid();
        InterviewId = interviewId;
        Questions = questions;
        Model = model;
        CreatedAt = DateTime.UtcNow;
    }

    public static InterviewQuestionSet Create(Guid interviewId, string questions, string model)
    {
        if (interviewId == Guid.Empty)
            throw new ArgumentException("InterviewId is required.", nameof(interviewId));

        if (string.IsNullOrWhiteSpace(questions))
            throw new ArgumentException("Questions are required.", nameof(questions));

        return new InterviewQuestionSet(interviewId, questions, model);
    }
}

/// <summary>Una pregunta generada (categoría y dificultad normalizadas).</summary>
public sealed record InterviewQuestion(
    string Question,
    string Category,
    string Difficulty);
