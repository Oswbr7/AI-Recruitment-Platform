namespace AiService.Domain.Entities;

/// <summary>
/// Documento indexado para búsqueda semántica (E5, docs/ai-roadmap.md):
/// un candidato o vacante convertido en texto + su embedding (768 dims,
/// nomic-embed-text). El vector se persiste en pgvector (columna
/// vector(768)); el dominio lo maneja como float[] para no acoplar el
/// centro a la librería Pgvector (la conversión vive en EF).
/// </summary>
public class DocumentEmbedding
{
    public const int Dimensions = 768;

    public Guid Id { get; private set; }

    /// <summary>"candidate" | "job" — el tipo de entidad indexada.</summary>
    public string SourceType { get; private set; } = string.Empty;

    public Guid SourceId { get; private set; }

    /// <summary>Texto indexado (snippet para mostrar en resultados).</summary>
    public string Text { get; private set; } = string.Empty;

    public float[] Embedding { get; private set; } = [];

    public DateTime UpdatedAt { get; private set; }

    private DocumentEmbedding() { }

    private DocumentEmbedding(
        string sourceType,
        Guid sourceId,
        string text,
        float[] embedding)
    {
        Id = Guid.NewGuid();
        SourceType = sourceType;
        SourceId = sourceId;
        Text = text;
        Embedding = embedding;
        UpdatedAt = DateTime.UtcNow;
    }

    public static DocumentEmbedding Create(
        string sourceType,
        Guid sourceId,
        string text,
        float[] embedding)
    {
        if (string.IsNullOrWhiteSpace(sourceType))
            throw new ArgumentException("SourceType is required.", nameof(sourceType));

        if (sourceId == Guid.Empty)
            throw new ArgumentException("SourceId is required.", nameof(sourceId));

        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Text is required.", nameof(text));

        if (embedding.Length != Dimensions)
            throw new ArgumentException(
                $"Embedding must have {Dimensions} dimensions.", nameof(embedding));

        return new DocumentEmbedding(sourceType, sourceId, text, embedding);
    }

    /// <summary>Re-indexa: reemplaza texto y vector.</summary>
    public void Update(string text, float[] embedding)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Text is required.", nameof(text));

        if (embedding.Length != Dimensions)
            throw new ArgumentException(
                $"Embedding must have {Dimensions} dimensions.", nameof(embedding));

        Text = text;
        Embedding = embedding;
        UpdatedAt = DateTime.UtcNow;
    }
}
