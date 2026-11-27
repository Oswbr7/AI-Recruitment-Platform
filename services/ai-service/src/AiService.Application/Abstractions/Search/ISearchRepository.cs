using AiService.Domain.Entities;

namespace AiService.Application.Abstractions.Search;

/// <summary>
/// Store vectorial (pgvector en producción; fake en tests de integración
/// porque EF InMemory no ejecuta el operador coseno de pgvector).
/// </summary>
public interface ISearchRepository
{
    Task<DocumentEmbedding?> GetBySourceAsync(
        string sourceType,
        Guid sourceId,
        CancellationToken cancellationToken);

    Task AddAsync(DocumentEmbedding document, CancellationToken cancellationToken);

    Task UpdateAsync(DocumentEmbedding document, CancellationToken cancellationToken);

    /// <summary>Top-K por similitud coseno (1 - distancia) para el tipo dado.</summary>
    Task<IReadOnlyList<SearchHit>> SearchAsync(
        float[] queryEmbedding,
        string sourceType,
        int limit,
        CancellationToken cancellationToken);
}

public sealed record SearchHit(
    Guid SourceId,
    string SourceType,
    string Text,
    double Similarity);
