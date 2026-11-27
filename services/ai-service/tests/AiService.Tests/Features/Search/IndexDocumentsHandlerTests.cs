using AiService.Application.Abstractions.Search;
using AiService.Application.Features.Search.IndexDocuments;
using AiService.Domain.Entities;
using AiService.Domain.Repositories;
using Moq;

namespace AiService.Tests.Features.Search;

public class IndexDocumentsHandlerTests
{
    private readonly Mock<ISearchRepository> _repository = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private IndexDocumentsHandler CreateHandler(IEmbeddingClient embeddings) =>
        new(_repository.Object, embeddings, _unitOfWork.Object);

    private sealed class FakeEmbeddingClient : IEmbeddingClient
    {
        public Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken)
        {
            return Task.FromResult(new float[DocumentEmbedding.Dimensions]);
        }
    }

    [Fact]
    public async Task Handle_EmptyDocuments_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler(new FakeEmbeddingClient())
                .Handle(new IndexDocumentsCommand("candidate", []), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_NewDocuments_AddsAndSavesOnce()
    {
        _repository.Setup(x => x.GetBySourceAsync(
                It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DocumentEmbedding?)null);

        var result = await CreateHandler(new FakeEmbeddingClient())
            .Handle(
                new IndexDocumentsCommand("candidate",
                [
                    new IndexDocumentItem(Guid.NewGuid(), "Backend developer .NET"),
                    new IndexDocumentItem(Guid.NewGuid(), "Frontend developer React"),
                ]),
                CancellationToken.None);

        Assert.Equal(2, result.Indexed);
        Assert.Equal(2, result.Total);

        _repository.Verify(
            x => x.AddAsync(It.IsAny<DocumentEmbedding>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2));
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_ExistingDocument_UpdatesInsteadOfAdding()
    {
        var existing = DocumentEmbedding.Create(
            "candidate", Guid.NewGuid(), "texto viejo", new float[DocumentEmbedding.Dimensions]);
        _repository.Setup(x => x.GetBySourceAsync(
                "candidate", existing.SourceId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var result = await CreateHandler(new FakeEmbeddingClient())
            .Handle(
                new IndexDocumentsCommand("candidate",
                [new IndexDocumentItem(existing.SourceId, "texto nuevo")]),
                CancellationToken.None);

        Assert.Equal(1, result.Indexed);
        Assert.Equal("texto nuevo", existing.Text);

        _repository.Verify(
            x => x.UpdateAsync(existing, It.IsAny<CancellationToken>()),
            Times.Once);
        _repository.Verify(
            x => x.AddAsync(It.IsAny<DocumentEmbedding>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
