using BuildingBlocks.Application.Abstractions.AI;
using JobService.Application.Features.Jobs.GenerateJobInsights;
using JobService.Domain.Entities;
using JobService.Domain.Enums;
using JobService.Domain.Repositories;
using Moq;

namespace JobService.Tests.Features.Jobs.GenerateJobInsights;

public class GenerateJobInsightsHandlerTests
{
    private readonly Mock<IJobRepository> _jobs = new();
    private readonly Mock<IJobInsightRepository> _insights = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private GenerateJobInsightsHandler CreateHandler(
        ILlmClient llm,
        bool aiEnabled = true)
    {
        return new GenerateJobInsightsHandler(
            _jobs.Object,
            _insights.Object,
            _unitOfWork.Object,
            llm,
            new AiOptions { Enabled = aiEnabled, Model = "fake-model" });
    }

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
    public async Task Handle_AiDisabled_ThrowsWithInstructions()
    {
        var handler = CreateHandler(new FakeLlmClient("{}"), aiEnabled: false);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.Handle(new GenerateJobInsightsCommand(Guid.NewGuid()), CancellationToken.None));

        Assert.Contains("AI", ex.Message, StringComparison.OrdinalIgnoreCase);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_JobNotFound_ReturnsNull()
    {
        _jobs.Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Job?)null);

        var result = await CreateHandler(new FakeLlmClient("{}"))
            .Handle(new GenerateJobInsightsCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Null(result);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_ValidJson_PersistsInsight()
    {
        var job = ExistingJob();
        _jobs.Setup(x => x.GetByIdAsync(job.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);

        var llm = new FakeLlmClient("""
            {
              "summary": "Vacante senior de backend.",
              "requiredSkills": [".NET", "PostgreSQL"],
              "seniorityEstimate": "Senior",
              "interviewFocus": ["Arquitectura", "APIs"]
            }
            """);

        var result = await CreateHandler(llm)
            .Handle(new GenerateJobInsightsCommand(job.Id), CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Vacante senior de backend.", result!.Summary);
        Assert.Equal(2, result.RequiredSkills.Count);
        Assert.Equal("Senior", result.SeniorityEstimate);
        Assert.Equal("fake-model", result.Model);

        _insights.Verify(
            x => x.AddAsync(It.Is<JobInsight>(i =>
                i.JobId == job.Id && i.Summary == "Vacante senior de backend."),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_InvalidJson_ThrowsWithClearMessage()
    {
        var job = ExistingJob();
        _jobs.Setup(x => x.GetByIdAsync(job.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler(new FakeLlmClient("esto no es json"))
                .Handle(new GenerateJobInsightsCommand(job.Id), CancellationToken.None));

        Assert.Contains("JSON", ex.Message);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_ExistingInsight_ReplacesIt()
    {
        var job = ExistingJob();
        _jobs.Setup(x => x.GetByIdAsync(job.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);

        var existing = JobInsight.Create(
            job.Id, "viejo", "[]", "Junior", "[]", "old-model");
        _insights.Setup(x => x.GetByJobIdAsync(job.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var llm = new FakeLlmClient("""
            { "summary": "nuevo", "requiredSkills": [], "seniorityEstimate": "Senior", "interviewFocus": [] }
            """);

        var result = await CreateHandler(llm)
            .Handle(new GenerateJobInsightsCommand(job.Id), CancellationToken.None);

        Assert.Equal("nuevo", result!.Summary);
        _insights.Verify(
            x => x.DeleteAsync(existing, It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
