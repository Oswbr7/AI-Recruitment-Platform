namespace InterviewService.Domain.Entities;

/// <summary>
/// Resumen de feedback de un candidato generado con IA (E5+,
/// docs/ai-roadmap.md): agrega TODOS los feedbacks del candidato a través
/// de sus entrevistas en un resumen ejecutivo con fortalezas, preocupaciones
/// y recomendación global. Cache regenerable por candidato.
/// </summary>
public class CandidateFeedbackSummary
{
    public Guid Id { get; private set; }

    public Guid CandidateId { get; private set; }

    public string Summary { get; private set; } = string.Empty;

    /// <summary>JSON serializado (string[]).</summary>
    public string Strengths { get; private set; } = string.Empty;

    /// <summary>JSON serializado (string[]).</summary>
    public string Concerns { get; private set; } = string.Empty;

    /// <summary>Recomendación global (Recommendation enum como string).</summary>
    public string OverallRecommendation { get; private set; } = string.Empty;

    /// <summary>Cuántos feedbacks se agregaron para este resumen.</summary>
    public int FeedbackCount { get; private set; }

    public string Model { get; private set; } = string.Empty;

    public DateTime CreatedAt { get; private set; }

    private CandidateFeedbackSummary() { }

    private CandidateFeedbackSummary(
        Guid candidateId,
        string summary,
        string strengths,
        string concerns,
        string overallRecommendation,
        int feedbackCount,
        string model)
    {
        Id = Guid.NewGuid();
        CandidateId = candidateId;
        Summary = summary;
        Strengths = strengths;
        Concerns = concerns;
        OverallRecommendation = overallRecommendation;
        FeedbackCount = feedbackCount;
        Model = model;
        CreatedAt = DateTime.UtcNow;
    }

    public static CandidateFeedbackSummary Create(
        Guid candidateId,
        string summary,
        string strengths,
        string concerns,
        string overallRecommendation,
        int feedbackCount,
        string model)
    {
        if (candidateId == Guid.Empty)
            throw new ArgumentException("CandidateId is required.", nameof(candidateId));

        if (string.IsNullOrWhiteSpace(summary))
            throw new ArgumentException("Summary is required.", nameof(summary));

        return new CandidateFeedbackSummary(
            candidateId,
            summary,
            strengths,
            concerns,
            overallRecommendation,
            feedbackCount,
            model);
    }
}
