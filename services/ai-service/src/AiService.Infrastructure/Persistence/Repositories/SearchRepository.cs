using AiService.Application.Abstractions.Search;
using AiService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Pgvector;

namespace AiService.Infrastructure.Persistence.Repositories;

/// <summary>
/// Store vectorial pgvector (E5): búsqueda por distancia coseno con el
/// operador &lt;=&gt; (SQL crudo — EF no traduce el operador de pgvector a
/// LINQ de forma portable). La migración crea la extensión vector.
/// </summary>
public class SearchRepository : ISearchRepository
{
    private readonly AiServiceDbContext _context;

    public SearchRepository(AiServiceDbContext context)
    {
        _context = context;
    }

    public async Task<DocumentEmbedding?> GetBySourceAsync(
        string sourceType,
        Guid sourceId,
        CancellationToken cancellationToken)
    {
        return await _context.DocumentEmbeddings
            .FirstOrDefaultAsync(
                x => x.SourceType == sourceType && x.SourceId == sourceId,
                cancellationToken);
    }

    public async Task AddAsync(DocumentEmbedding document, CancellationToken cancellationToken)
    {
        await _context.DocumentEmbeddings.AddAsync(document, cancellationToken);
    }

    public Task UpdateAsync(DocumentEmbedding document, CancellationToken cancellationToken)
    {
        _context.DocumentEmbeddings.Update(document);

        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(
        float[] queryEmbedding,
        string sourceType,
        int limit,
        CancellationToken cancellationToken)
    {
        var vector = new Vector(queryEmbedding);

        var rows = await _context.Database
            .SqlQuery<SearchHitRow>($"""
                SELECT "SourceId", "SourceType", "Text",
                       1 - ("Embedding" <=> {vector}) AS "Similarity"
                FROM "DocumentEmbeddings"
                WHERE "SourceType" = {sourceType}
                ORDER BY "Embedding" <=> {vector}
                LIMIT {limit}
                """)
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new SearchHit(r.SourceId, r.SourceType, r.Text, r.Similarity))
            .ToList();
    }

    private sealed class SearchHitRow
    {
        public Guid SourceId { get; set; }

        public string SourceType { get; set; } = string.Empty;

        public string Text { get; set; } = string.Empty;

        public double Similarity { get; set; }
    }
}
