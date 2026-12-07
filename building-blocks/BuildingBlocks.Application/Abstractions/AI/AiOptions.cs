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

    /// <summary>
    /// Routing de modelos por tarea (opcional): clave = nombre de
    /// <see cref="AiTask"/> (p.ej. "jobInsights"), valor = modelo. Las tareas
    /// sin entrada caen en <see cref="Model"/>. Se aplica en el último salto
    /// hacia el LLM (quien hable con Ollama), así funciona tanto en el
    /// gateway como en el modo Ollama directo. Rotar modelos = cambiar env
    /// var, sin tocar código.
    /// </summary>
    public Dictionary<string, string>? Models { get; init; }

    /// <summary>Resuelve el modelo para una tarea (fallback: <see cref="Model"/>).</summary>
    public string ResolveModel(AiTask task)
    {
        if (Models is not null &&
            Models.TryGetValue(task.ToString(), out var model) &&
            !string.IsNullOrWhiteSpace(model))
        {
            return model;
        }

        return Model;
    }

    [Range(5, 600)]
    public int TimeoutSeconds { get; init; } = 120;
}
