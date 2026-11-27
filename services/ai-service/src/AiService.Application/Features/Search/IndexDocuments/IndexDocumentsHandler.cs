using AiService.Application.Abstractions.Search;
using AiService.Domain.Entities;
using AiService.Domain.Repositories;
using MediatR;

namespace AiService.Application.Features.Search.IndexDocuments;

/// <summary>
/// Indexa documentos para búsqueda semántica (E5): el CALLER envía los
/// textos (mismo patrón que el rerank — sin llamadas inter-servicios); el
/// ai-service los embebe y los guarda en pgvector. Upsert por (tipo, id).
/// </summary>
public sealed record IndexDocumentsCommand(
    string SourceType,
    List<IndexDocumentItem> Documents
) : IRequest<IndexDocumentsResult>;

public sealed record IndexDocumentItem(Guid SourceId, string Text);

public sealed record IndexDocumentsResult(int Indexed, int Total);

public sealed class IndexDocumentsHandler
    : IRequestHandler<IndexDocumentsCommand, IndexDocumentsResult>
{
    private const int MaxDocumentsPerBatch = 100;
    private const int MaxTextChars = 2000;

    private readonly ISearchRepository _repository;
    private readonly IEmbeddingClient _embeddings;
    private readonly IUnitOfWork _unitOfWork;

    public IndexDocumentsHandler(
        ISearchRepository repository,
        IEmbeddingClient embeddings,
        IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _embeddings = embeddings;
        _unitOfWork = unitOfWork;
    }

    public async Task<IndexDocumentsResult> Handle(
        IndexDocumentsCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.SourceType))
            throw new InvalidOperationException("SourceType is required.");

        if (request.Documents.Count == 0)
            throw new InvalidOperationException("At least one document is required.");

        if (request.Documents.Count > MaxDocumentsPerBatch)
            throw new InvalidOperationException(
                $"Maximum {MaxDocumentsPerBatch} documents per batch.");

        var indexed = 0;

        foreach (var item in request.Documents)
        {
            var text = item.Text.Trim();
            if (text.Length == 0)
                continue;

            if (text.Length > MaxTextChars)
                text = text[..MaxTextChars];

            var embedding = await _embeddings.EmbedAsync(text, cancellationToken);

            var existing = await _repository.GetBySourceAsync(
                request.SourceType, item.SourceId, cancellationToken);

            if (existing is null)
            {
                await _repository.AddAsync(
                    DocumentEmbedding.Create(
                        request.SourceType, item.SourceId, text, embedding),
                    cancellationToken);
            }
            else
            {
                existing.Update(text, embedding);
                await _repository.UpdateAsync(existing, cancellationToken);
            }

            indexed++;
        }

        if (indexed > 0)
            await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new IndexDocumentsResult(indexed, request.Documents.Count);
    }
}
