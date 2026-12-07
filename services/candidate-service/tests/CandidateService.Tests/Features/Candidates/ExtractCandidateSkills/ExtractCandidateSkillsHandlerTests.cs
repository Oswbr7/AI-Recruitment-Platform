using BuildingBlocks.Application.Abstractions.AI;
using CandidateService.Application.Features.Candidates.ExtractCandidateSkills;
using CandidateService.Domain.Entities;
using CandidateService.Domain.Repositories;
using Moq;

namespace CandidateService.Tests.Features.Candidates.ExtractCandidateSkills;

public class ExtractCandidateSkillsHandlerTests
{
    private readonly Mock<ICandidateRepository> _candidates = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private ExtractCandidateSkillsHandler CreateHandler(ILlmClient llm, bool aiEnabled = true) =>
        new(_candidates.Object, _unitOfWork.Object, llm,
            new AiOptions { Enabled = aiEnabled, Model = "fake-model" });

    private static Candidate ExistingCandidate() =>
        Candidate.Create("María", "López", "maria@example.com");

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
                .Handle(new ExtractCandidateSkillsCommand(Guid.NewGuid()), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_CandidateNotFound_ReturnsNull()
    {
        _candidates.Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Candidate?)null);

        var result = await CreateHandler(new FakeLlmClient("{}"))
            .Handle(new ExtractCandidateSkillsCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task Handle_ValidJson_SanitizesAndPersists()
    {
        var candidate = ExistingCandidate();
        _candidates.Setup(x => x.GetByIdAsync(candidate.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidate);

        var llm = new FakeLlmClient("""
            { "skills": ["React", " TypeScript ", "react", ""] }
            """);

        var result = await CreateHandler(llm)
            .Handle(new ExtractCandidateSkillsCommand(candidate.Id), CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(new List<string> { "React", "TypeScript" }, result!.Skills);
        Assert.Equal(new List<string> { "React", "TypeScript" }, candidate.Skills);

        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
