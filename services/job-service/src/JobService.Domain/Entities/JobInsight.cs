using JobService.Domain.Enums;

namespace JobService.Domain.Entities;

/// <summary>
/// Insights de IA sobre una vacante (Etapa 1 del plan de IA — docs/ai-roadmap.md).
/// Persistidos como cache regenerable: no se re-generan en cada consulta; el
/// botón "Regenerar" los reemplaza. El modelo que los produjo se guarda para
/// auditar/cambiar de modelo sin ambigüedad.
/// </summary>
public class JobInsight
{
    public Guid Id { get; private set; }

    public Guid JobId { get; private set; }

    public string Summary { get; private set; } = string.Empty;

    public string RequiredSkills { get; private set; } = string.Empty; // JSON serializado (string[])

    public string SeniorityEstimate { get; private set; } = string.Empty;

    public string InterviewFocus { get; private set; } = string.Empty; // JSON serializado (string[])

    public string Model { get; private set; } = string.Empty;

    public DateTime CreatedAt { get; private set; }

    private JobInsight() { }

    private JobInsight(
        Guid jobId,
        string summary,
        string requiredSkills,
        string seniorityEstimate,
        string interviewFocus,
        string model)
    {
        Id = Guid.NewGuid();
        JobId = jobId;
        Summary = summary;
        RequiredSkills = requiredSkills;
        SeniorityEstimate = seniorityEstimate;
        InterviewFocus = interviewFocus;
        Model = model;
        CreatedAt = DateTime.UtcNow;
    }

    public static JobInsight Create(
        Guid jobId,
        string summary,
        string requiredSkills,
        string seniorityEstimate,
        string interviewFocus,
        string model)
    {
        if (jobId == Guid.Empty)
            throw new ArgumentException("JobId is required.", nameof(jobId));

        if (string.IsNullOrWhiteSpace(summary))
            throw new ArgumentException("Summary is required.", nameof(summary));

        return new JobInsight(
            jobId,
            summary,
            requiredSkills,
            seniorityEstimate,
            interviewFocus,
            model);
    }
}
