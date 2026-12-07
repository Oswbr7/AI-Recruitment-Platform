namespace BuildingBlocks.Application.Abstractions.AI;

/// <summary>
/// Cliente LLM abstraído: la única puerta de la lógica de negocio hacia la
/// IA. Un Fake en tests, OllamaLlmClient en producción, OpenAI después
/// cambiando la implementación — la lógica de IA es siempre testeable.
/// </summary>
public interface ILlmClient
{
    /// <summary>
    /// <paramref name="task"/> clasifica la tarea para el routing de modelos
    /// (config-driven en el último salto hacia el LLM). Default
    /// <see cref="AiTask.General"/>: los consumidores que no pasan tarea
    /// usan el modelo por defecto y nada se rompe.
    /// </summary>
    Task<string> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        AiTask task = AiTask.General,
        CancellationToken cancellationToken = default);
}
