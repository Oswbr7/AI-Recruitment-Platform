using AiService.Application.Abstractions.Search;
using MediatR;

namespace AiService.Application.Features.Search.SearchCandidates;

/// <summary>
/// Búsqueda semántica (E5): embebe la consulta y devuelve el top-K por
/// similitud coseno del tipo de documento indicado.
/// </summary>
public sealed record SearchDocumentsQuery(
    string Query,
    string SourceType,
    int Limit = 5
) : IRequest<IReadOnlyList<SearchHit>>;

public sealed class SearchDocumentsHandler
    : IRequestHandler<SearchDocumentsQuery, IReadOnlyList<SearchHit>>
{
    private const int MaxLimit = 20;

    private readonly ISearchRepository _repository;
    private readonly IEmbeddingClient _embeddings;

    public SearchDocumentsHandler(
        ISearchRepository repository,
        IEmbeddingClient embeddings)
    {
        _repository = repository;
        _embeddings = embeddings;
    }

    public async Task<IReadOnlyList<SearchHit>> Handle(
        SearchDocumentsQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
            throw new InvalidOperationException("Query is required.");

        var limit = Math.Clamp(request.Limit, 1, MaxLimit);

        var queryEmbedding = await _embeddings.EmbedAsync(request.Query, cancellationToken);

        return await _repository.SearchAsync(
            queryEmbedding,
            request.SourceType,
            limit,
            cancellationToken);
    }
}
