namespace AiService.Application.Abstractions.Search;

/// <summary>
/// Cliente de embeddings (Ollama /api/embed con nomic-embed-text).
/// Abstraído como ILlmClient: fake en tests, Ollama en producción.
/// </summary>
public interface IEmbeddingClient
{
    Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken);
}
