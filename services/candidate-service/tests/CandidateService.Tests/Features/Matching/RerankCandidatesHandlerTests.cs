using BuildingBlocks.Application.Abstractions.AI;
using CandidateService.Application.Features.Matching.RerankCandidates;
using CandidateService.Domain.Entities;
using CandidateService.Domain.Repositories;
using Moq;

namespace CandidateService.Tests.Features.Matching;

public class RerankCandidatesHandlerTests
{
    private readonly Mock<ICandidateRepository> _candidates = new();

    private RerankCandidatesHandler CreateHandler(ILlmClient llm, bool aiEnabled = true) =>
        new(_candidates.Object, llm, new AiOptions { Enabled = aiEnabled, Model = "fake-model" });

    private static RerankJobInfo Job() =>
        new("Backend Developer", "APIs .NET", "MidLevel", "Guadalajara", "Hybrid",
            [".NET", "PostgreSQL"]);

    private static Candidate NewCandidate(string firstName, string lastName, string headline)
    {
        var c = Candidate.Create(firstName, lastName, $"{firstName.ToLower()}@example.com");
        typeof(Candidate).GetProperty("Headline")!.SetValue(c, headline);
        return c;
    }

    private void SetupCandidates(params Candidate[] candidates)
    {
        _candidates.Setup(x => x.GetByIdsAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidates.ToList());
    }

    private sealed class FakeLlmClient(string response) : ILlmClient
    {
        public Task<string> CompleteAsync(
            string systemPrompt,
            string userPrompt,
            AiTask task = AiTask.General,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(response);
        }
    }

    [Fact]
    public async Task Handle_AiDisabled_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler(new FakeLlmClient("{}"), aiEnabled: false)
                .Handle(new RerankCandidatesCommand(Job(), [Guid.NewGuid()]), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_EmptyCandidateIds_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler(new FakeLlmClient("{}"))
                .Handle(new RerankCandidatesCommand(Job(), []), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_NoCandidatesFound_ReturnsNull()
    {
        _candidates.Setup(x => x.GetByIdsAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await CreateHandler(new FakeLlmClient("{}"))
            .Handle(new RerankCandidatesCommand(Job(), [Guid.NewGuid()]), CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task Handle_ValidRanking_OrdersByAiRank()
    {
        var ana = NewCandidate("Ana", "Backend", "Backend Developer .NET");
        var luis = NewCandidate("Luis", "Frontend", "Frontend Developer React");
        SetupCandidates(ana, luis);

        var llm = new FakeLlmClient($$"""
            { "ranking": [
              { "candidateId": "{{ana.Id}}", "score": 92, "reason": "Stack alineado con la vacante." },
              { "candidateId": "{{luis.Id}}", "score": 41, "reason": "Perfil frontend para vacante backend." }
            ] }
            """);

        var result = await CreateHandler(llm)
            .Handle(new RerankCandidatesCommand(Job(), [ana.Id, luis.Id]), CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(2, result!.Items.Count);
        Assert.Equal(ana.Id, result.Items[0].CandidateId);
        Assert.Equal(1, result.Items[0].AiRank);
        Assert.Equal(92, result.Items[0].AiScore);
        Assert.Contains("alineado", result.Items[0].Reason);
        Assert.Equal("fake-model", result.Model);
    }

    [Fact]
    public async Task Handle_LlmOmitsCandidate_AppendsAtEnd()
    {
        var ana = NewCandidate("Ana", "Backend", "Backend");
        var luis = NewCandidate("Luis", "Frontend", "Frontend");
        SetupCandidates(ana, luis);

        // El LLM solo evalúa a Ana; Luis debe aparecer al final, no perderse.
        var llm = new FakeLlmClient($$"""
            { "ranking": [
              { "candidateId": "{{ana.Id}}", "score": 90, "reason": "Fit alto." }
            ] }
            """);

        var result = await CreateHandler(llm)
            .Handle(new RerankCandidatesCommand(Job(), [ana.Id, luis.Id]), CancellationToken.None);

        Assert.Equal(2, result!.Items.Count);
        Assert.Equal(ana.Id, result.Items[0].CandidateId);
        Assert.Equal(luis.Id, result.Items[1].CandidateId);
        Assert.Null(result.Items[1].AiScore);
        Assert.Equal("Sin evaluación de la IA.", result.Items[1].Reason);
    }

    [Fact]
    public async Task Handle_LlmInventsIds_FiltersThemOut()
    {
        var ana = NewCandidate("Ana", "Backend", "Backend");
        SetupCandidates(ana);

        var llm = new FakeLlmClient($$"""
            { "ranking": [
              { "candidateId": "{{Guid.NewGuid()}}", "score": 99, "reason": "Id inventado." },
              { "candidateId": "{{ana.Id}}", "score": 80, "reason": "Real." }
            ] }
            """);

        var result = await CreateHandler(llm)
            .Handle(new RerankCandidatesCommand(Job(), [ana.Id]), CancellationToken.None);

        Assert.Single(result!.Items);
        Assert.Equal(ana.Id, result.Items[0].CandidateId);
        Assert.Equal(1, result.Items[0].AiRank);
    }
}
