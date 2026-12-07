using BuildingBlocks.Application.Abstractions.AI;
using InterviewService.Application.Features.Interviews.GenerateFeedbackSummary;
using InterviewService.Domain.Entities;
using InterviewService.Domain.Enums;
using InterviewService.Domain.Repositories;
using Moq;

namespace InterviewService.Tests.Features.Interviews.GenerateFeedbackSummary;

public class GenerateFeedbackSummaryHandlerTests
{
    private readonly Mock<IInterviewFeedbackRepository> _feedbacks = new();
    private readonly Mock<ICandidateFeedbackSummaryRepository> _summaries = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private GenerateFeedbackSummaryHandler CreateHandler(ILlmClient llm, bool aiEnabled = true) =>
        new(_feedbacks.Object, _summaries.Object, _unitOfWork.Object, llm,
            new AiOptions { Enabled = aiEnabled, Model = "fake-model" });

    private static InterviewFeedback Feedback(Recommendation recommendation, string comments) =>
        InterviewFeedback.Create(
            Guid.NewGuid(), Guid.NewGuid(),
            technicalScore: 4, communicationScore: 5,
            problemSolvingScore: 4, cultureFitScore: 5,
            comments, recommendation);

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
                .Handle(new GenerateFeedbackSummaryCommand(Guid.NewGuid()), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_NoFeedbacks_Throws()
    {
        _feedbacks.Setup(x => x.GetByCandidateIdAsync(
                It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler(new FakeLlmClient("{}"))
                .Handle(new GenerateFeedbackSummaryCommand(Guid.NewGuid()), CancellationToken.None));

        Assert.Contains("feedback", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Handle_ValidJson_PersistsSummaryWithRecommendation()
    {
        var candidateId = Guid.NewGuid();
        _feedbacks.Setup(x => x.GetByCandidateIdAsync(candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                Feedback(Recommendation.StrongHire, "Excelente en system design."),
                Feedback(Recommendation.Hire, "Muy buena comunicación."),
            ]);

        var llm = new FakeLlmClient("""
            {
              "summary": "Candidato sólido con consistencia en técnica y comunicación.",
              "strengths": ["System design", "Comunicación"],
              "concerns": [],
              "overallRecommendation": "stronghire"
            }
            """);

        var result = await CreateHandler(llm)
            .Handle(new GenerateFeedbackSummaryCommand(candidateId), CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(2, result!.FeedbackCount);
        Assert.Equal("StrongHire", result.OverallRecommendation); // normalizada del enum
        Assert.Equal(2, result.Strengths.Count);
        Assert.Empty(result.Concerns);

        _summaries.Verify(
            x => x.AddAsync(
                It.Is<CandidateFeedbackSummary>(s =>
                    s.CandidateId == candidateId && s.FeedbackCount == 2),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_InvalidRecommendation_FallsBackToNeutral()
    {
        var candidateId = Guid.NewGuid();
        _feedbacks.Setup(x => x.GetByCandidateIdAsync(candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([Feedback(Recommendation.Hire, "Bien.")]);

        var llm = new FakeLlmClient("""
            {
              "summary": "Resumen.",
              "strengths": [],
              "concerns": [],
              "overallRecommendation": "MaybeHire"
            }
            """);

        var result = await CreateHandler(llm)
            .Handle(new GenerateFeedbackSummaryCommand(candidateId), CancellationToken.None);

        Assert.Equal("Neutral", result!.OverallRecommendation);
    }

    [Fact]
    public async Task Handle_ExistingSummary_ReplacesIt()
    {
        var candidateId = Guid.NewGuid();
        _feedbacks.Setup(x => x.GetByCandidateIdAsync(candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([Feedback(Recommendation.Hire, "Bien.")]);

        var existing = CandidateFeedbackSummary.Create(
            candidateId, "viejo", "[]", "[]", "Hire", 1, "old-model");
        _summaries.Setup(x => x.GetByCandidateIdAsync(candidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var llm = new FakeLlmClient("""
            { "summary": "nuevo", "strengths": [], "concerns": [], "overallRecommendation": "Hire" }
            """);

        var result = await CreateHandler(llm)
            .Handle(new GenerateFeedbackSummaryCommand(candidateId), CancellationToken.None);

        Assert.Equal("nuevo", result!.Summary);
        _summaries.Verify(
            x => x.DeleteAsync(existing, It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
