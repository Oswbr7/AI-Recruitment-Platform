using System.ComponentModel.DataAnnotations;

namespace BuildingBlocks.Application.Abstractions.AI;

/// <summary>
/// Configuración del cliente LLM (Ollama local por defecto). Enabled=false
/// por defecto: sin Ollama instalado el sistema sigue 100% funcional y los
/// tests nunca dependen de un LLM vivo.
/// </summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";

    public bool Enabled { get; init; } = false;

    [Required]
    public string BaseUrl { get; init; } = "http://localhost:11434";

    [Required]
    public string Model { get; init; } = "llama3.2";

    /// <summary>
    /// Modelo de embeddings (E5). Los modelos de chat (llama3.2) no generan
    /// embeddings en este setup; el dedicado nomic-embed-text produce 768
    /// dimensiones.
    /// </summary>
    [Required]
    public string EmbeddingModel { get; init; } = "nomic-embed-text";

    /// <summary>
    /// URL del ai-service como gateway LLM (consolidación, docs/ai-roadmap.md).
    /// Cuando tiene valor, las completion de los servicios consumidores se
    /// enrutan por el ai-service (POST /api/llm/complete) en vez de llamar a
    /// Ollama directo — un solo punto para modelo, reintentos, costos y
    /// fallback de proveedores. El ai-service mismo NO la define (él llama a
    /// Ollama directo; sin auto-referencia).
    /// </summary>
    public string? GatewayUrl { get; init; }

    [Range(5, 600)]
    public int TimeoutSeconds { get; init; } = 120;
}
