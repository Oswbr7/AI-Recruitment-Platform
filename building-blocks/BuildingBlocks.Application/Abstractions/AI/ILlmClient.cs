namespace BuildingBlocks.Application.Abstractions.AI;

/// <summary>
/// Cliente LLM abstraído: la única puerta de la lógica de negocio hacia la
/// IA. Un Fake en tests, OllamaLlmClient en producción, OpenAI después
/// cambiando la implementación — la lógica de IA es siempre testeable.
/// </summary>
public interface ILlmClient
{
    Task<string> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken);
}
