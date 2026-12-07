using BuildingBlocks.Application.Abstractions.AI;
using InterviewService.Application.Features.Interviews.GenerateQuestions;
using InterviewService.Domain.Entities;
using InterviewService.Domain.Enums;
using InterviewService.Domain.Repositories;
using Moq;

namespace InterviewService.Tests.Features.Interviews.GenerateQuestions;

public class GenerateInterviewQuestionsHandlerTests
{
    private readonly Mock<IInterviewRepository> _interviews = new();
    private readonly Mock<IInterviewQuestionSetRepository> _questionSets = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private GenerateInterviewQuestionsHandler CreateHandler(ILlmClient llm, bool aiEnabled = true) =>
        new(_interviews.Object, _questionSets.Object, _unitOfWork.Object, llm,
            new AiOptions { Enabled = aiEnabled, Model = "fake-model" });

    private static Interview ExistingInterview() =>
        Interview.Schedule(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "Entrevista técnica", null,
            InterviewType.Technical, InterviewStage.Technical,
            DateTime.UtcNow.AddDays(1), 60);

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
                .Handle(new GenerateInterviewQuestionsCommand(
                    Guid.NewGuid(), null, null, null, null), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_InterviewNotFound_ReturnsNull()
    {
        _interviews.Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Interview?)null);

        var result = await CreateHandler(new FakeLlmClient("{}"))
            .Handle(new GenerateInterviewQuestionsCommand(
                Guid.NewGuid(), null, null, null, null), CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task Handle_ValidJson_PersistsSanitizedQuestions()
    {
        var interview = ExistingInterview();
        _interviews.Setup(x => x.GetByIdAsync(interview.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(interview);

        var llm = new FakeLlmClient("""
            { "questions": [
              { "question": "¿Qué es dependency injection?", "category": "Technical", "difficulty": "Medium" },
              { "question": "Cuéntame de un conflicto en equipo", "category": "behavioral", "difficulty": "HARD" },
              { "question": "Pregunta con categoría inventada", "category": "Alien", "difficulty": "Ultra" }
            ] }
            """);

        var result = await CreateHandler(llm)
            .Handle(new GenerateInterviewQuestionsCommand(
                interview.Id, "Backend Developer", [".NET"], "Backend Dev", [".NET", "Docker"]),
                CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(3, result!.Questions.Count);

        // Categorías/dificultades normalizadas (case-insensitive, fallback).
        Assert.Equal("Technical", result.Questions[0].Category);
        Assert.Equal("Behavioral", result.Questions[1].Category);   // "behavioral" -> Behavioral
        Assert.Equal("Hard", result.Questions[1].Difficulty);       // "HARD" -> Hard
        Assert.Equal("Technical", result.Questions[2].Category);    // "Alien" -> fallback
        Assert.Equal("Medium", result.Questions[2].Difficulty);     // "Ultra" -> fallback

        Assert.Equal("fake-model", result.Model);

        _questionSets.Verify(
            x => x.AddAsync(It.Is<InterviewQuestionSet>(q => q.InterviewId == interview.Id),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_ExistingSet_ReplacesIt()
    {
        var interview = ExistingInterview();
        _interviews.Setup(x => x.GetByIdAsync(interview.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(interview);

        var existing = InterviewQuestionSet.Create(interview.Id, "[]", "old-model");
        _questionSets.Setup(x => x.GetByInterviewIdAsync(interview.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var llm = new FakeLlmClient("""
            { "questions": [ { "question": "Nueva", "category": "Culture", "difficulty": "Easy" } ] }
            """);

        var result = await CreateHandler(llm)
            .Handle(new GenerateInterviewQuestionsCommand(
                interview.Id, null, null, null, null), CancellationToken.None);

        Assert.Single(result!.Questions);
        _questionSets.Verify(
            x => x.DeleteAsync(existing, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_NoValidQuestions_Throws()
    {
        var interview = ExistingInterview();
        _interviews.Setup(x => x.GetByIdAsync(interview.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(interview);

        var llm = new FakeLlmClient("""{ "questions": [ { "question": "", "category": "Technical", "difficulty": "Easy" } ] }""");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler(llm)
                .Handle(new GenerateInterviewQuestionsCommand(
                    interview.Id, null, null, null, null), CancellationToken.None));
    }
}
