using BuildingBlocks.Application.Abstractions.AI;
using BuildingBlocks.Application.Abstractions.Storage;
using CandidateService.Application.Abstractions.Documents;
using CandidateService.Application.Features.Candidates.ParseCv;
using CandidateService.Domain.Entities;
using CandidateService.Domain.Repositories;
using Moq;

namespace CandidateService.Tests.Features.Candidates.ParseCv;

public class ParseCvHandlerTests
{
    private readonly Mock<ICandidateRepository> _candidates = new();
    private readonly Mock<IFileStorage> _storage = new();
    private readonly Mock<ICvTextExtractor> _extractor = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private ParseCvHandler CreateHandler(ILlmClient llm, bool aiEnabled = true) =>
        new(_candidates.Object, _storage.Object, _extractor.Object,
            _unitOfWork.Object, llm, new AiOptions { Enabled = aiEnabled, Model = "fake-model" });

    private static Candidate CandidateWithCv()
    {
        var candidate = Candidate.Create("Nombre", "Original", "nombre@example.com");
        candidate.AttachCv("cv.pdf", "application/pdf", "key/cv.pdf");
        return candidate;
    }

    private void SetupStorageAndExtraction(Candidate candidate, string text = "texto del cv")
    {
        _candidates.Setup(x => x.GetByIdAsync(candidate.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidate);
        _storage.Setup(x => x.OpenReadAsync("key/cv.pdf", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MemoryStream([1, 2, 3]));
        _extractor.Setup(x => x.ExtractAsync(
                It.IsAny<Stream>(), "application/pdf", It.IsAny<CancellationToken>()))
            .ReturnsAsync(text);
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
                .Handle(new ParseCvCommand(Guid.NewGuid()), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_CandidateNotFound_ReturnsNull()
    {
        _candidates.Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Candidate?)null);

        var result = await CreateHandler(new FakeLlmClient("{}"))
            .Handle(new ParseCvCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task Handle_NoCvAttached_Throws()
    {
        var candidate = Candidate.Create("Sin", "CV", "sincv@example.com");
        _candidates.Setup(x => x.GetByIdAsync(candidate.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidate);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler(new FakeLlmClient("{}"))
                .Handle(new ParseCvCommand(candidate.Id), CancellationToken.None));

        Assert.Contains("CV", ex.Message);
    }

    [Fact]
    public async Task Handle_ValidParse_AppliesProfileButKeepsIdentity()
    {
        var candidate = CandidateWithCv();
        SetupStorageAndExtraction(candidate);

        var llm = new FakeLlmClient("""
            {
              "headline": "Backend Developer .NET",
              "summary": "Backend developer con 6 años en .NET y PostgreSQL.",
              "yearsOfExperience": 6,
              "skills": [".NET", "PostgreSQL", "Docker"]
            }
            """);

        var result = await CreateHandler(llm)
            .Handle(new ParseCvCommand(candidate.Id), CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Backend Developer .NET", result!.Headline);
        Assert.Equal(6, result.YearsOfExperience);
        Assert.Equal(new List<string> { ".NET", "PostgreSQL", "Docker" }, result.Skills);

        // Identidad intacta: nombre y email NO los toca la IA.
        Assert.Equal("Nombre", result.FirstName);
        Assert.Equal("Original", result.LastName);
        Assert.Equal("nombre@example.com", result.Email);

        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_InvalidJson_Throws()
    {
        var candidate = CandidateWithCv();
        SetupStorageAndExtraction(candidate);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler(new FakeLlmClient("no json"))
                .Handle(new ParseCvCommand(candidate.Id), CancellationToken.None));
    }
}
