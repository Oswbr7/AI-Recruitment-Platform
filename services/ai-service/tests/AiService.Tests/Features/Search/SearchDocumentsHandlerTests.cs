using AiService.Application.Abstractions.Search;
using AiService.Application.Features.Search.SearchCandidates;
using Moq;

namespace AiService.Tests.Features.Search;

public class SearchDocumentsHandlerTests
{
    private readonly Mock<ISearchRepository> _repository = new();

    private SearchDocumentsHandler CreateHandler(IEmbeddingClient embeddings) =>
        new(_repository.Object, embeddings);

    private sealed class FakeEmbeddingClient : IEmbeddingClient
    {
        public Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken)
        {
            return Task.FromResult(new float[AiService.Domain.Entities.DocumentEmbedding.Dimensions]);
        }
    }

    [Fact]
    public async Task Handle_EmptyQuery_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler(new FakeEmbeddingClient())
                .Handle(new SearchDocumentsQuery("", "candidate"), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_ValidQuery_EmbedsAndSearches()
    {
        var hits = new List<SearchHit>
        {
            new(Guid.NewGuid(), "candidate", "Backend developer .NET", 0.87),
        };
        _repository.Setup(x => x.SearchAsync(
                It.IsAny<float[]>(), "candidate", 5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(hits);

        var result = await CreateHandler(new FakeEmbeddingClient())
            .Handle(new SearchDocumentsQuery("backend con docker", "candidate", 5), CancellationToken.None);

        Assert.Single(result);
        Assert.Equal(0.87, result[0].Similarity);

        _repository.Verify(x => x.SearchAsync(
            It.IsAny<float[]>(), "candidate", 5, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_LimitAboveMax_IsClamped()
    {
        _repository.Setup(x => x.SearchAsync(
                It.IsAny<float[]>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        await CreateHandler(new FakeEmbeddingClient())
            .Handle(new SearchDocumentsQuery("query", "candidate", 999), CancellationToken.None);

        _repository.Verify(x => x.SearchAsync(
            It.IsAny<float[]>(), It.IsAny<string>(), 20, It.IsAny<CancellationToken>()), Times.Once);
    }
}
