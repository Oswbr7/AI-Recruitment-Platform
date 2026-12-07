using BuildingBlocks.Application.Abstractions.AI;
using JobService.Application.Features.Jobs.ExtractJobSkills;
using JobService.Domain.Entities;
using JobService.Domain.Enums;
using JobService.Domain.Repositories;
using Moq;

namespace JobService.Tests.Features.Jobs.ExtractJobSkills;

public class ExtractJobSkillsHandlerTests
{
    private readonly Mock<IJobRepository> _jobs = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private ExtractJobSkillsHandler CreateHandler(ILlmClient llm, bool aiEnabled = true) =>
        new(_jobs.Object, _unitOfWork.Object, llm,
            new AiOptions { Enabled = aiEnabled, Model = "fake-model" });

    private static Job ExistingJob() =>
        Job.Create(
            "Backend Developer", "Descripción", "Engineering", "Guadalajara",
            EmploymentType.FullTime, ExperienceLevel.Senior, RemoteType.Hybrid);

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
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler(new FakeLlmClient("{}"), aiEnabled: false)
                .Handle(new ExtractJobSkillsCommand(Guid.NewGuid()), CancellationToken.None));

        Assert.Contains("AI", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Handle_JobNotFound_ReturnsNull()
    {
        _jobs.Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Job?)null);

        var result = await CreateHandler(new FakeLlmClient("{}"))
            .Handle(new ExtractJobSkillsCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task Handle_ValidJson_SanitizesAndPersists()
    {
        var job = ExistingJob();
        _jobs.Setup(x => x.GetByIdAsync(job.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);

        var llm = new FakeLlmClient("""
            { "skills": [".NET", " PostgreSQL ", ".NET", "postgresql", "Docker"] }
            """);

        var result = await CreateHandler(llm)
            .Handle(new ExtractJobSkillsCommand(job.Id), CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(new List<string> { ".NET", "PostgreSQL", "Docker" }, result!.Skills);
        Assert.Equal(new List<string> { ".NET", "PostgreSQL", "Docker" }, job.Skills);

        _jobs.Verify(x => x.UpdateAsync(job, It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_MoreThan20Skills_CapsAt20()
    {
        var job = ExistingJob();
        _jobs.Setup(x => x.GetByIdAsync(job.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);

        var many = string.Join(",", Enumerable.Range(1, 25).Select(i => $"\"Skill{i}\""));
        var llm = new FakeLlmClient($"{{ \"skills\": [{many}] }}");

        var result = await CreateHandler(llm)
            .Handle(new ExtractJobSkillsCommand(job.Id), CancellationToken.None);

        Assert.Equal(20, result!.Skills.Count);
    }

    [Fact]
    public async Task Handle_InvalidJson_Throws()
    {
        var job = ExistingJob();
        _jobs.Setup(x => x.GetByIdAsync(job.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler(new FakeLlmClient("no json"))
                .Handle(new ExtractJobSkillsCommand(job.Id), CancellationToken.None));
    }
}
