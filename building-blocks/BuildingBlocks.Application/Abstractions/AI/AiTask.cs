namespace BuildingBlocks.Application.Abstractions.AI;

/// <summary>
/// Tipo de tarea de IA que dispara una completion. El gateway (ai-service)
/// lo usa para enrutar a un modelo por tarea (config Ai:Models:{Tarea}) con
/// fallback al modelo por defecto (Ai:Model). Se serializa como string
/// (nombre del enum) en el contrato HTTP — nunca como número.
/// </summary>
public enum AiTask
{
    /// <summary>Completions sin clasificar: siempre usan el modelo por defecto.</summary>
    General = 0,

    JobInsights = 1,

    SkillsExtraction = 2,

    CvParsing = 3,

    MatchingRerank = 4,

    InterviewQuestions = 5,

    FeedbackSummary = 6,
}
