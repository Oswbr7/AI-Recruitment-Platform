using FluentValidation.TestHelper;
using InterviewService.Application.Features.Interviews.Feedback.SubmitFeedback;
using InterviewService.Application.Features.Interviews.Update;
using InterviewService.Domain.Enums;

namespace InterviewService.Tests.Features.Interviews.Validators;

public class UpdateInterviewValidatorTests
{
    private readonly UpdateInterviewValidator _validator = new();

    private static UpdateInterviewCommand ValidCommand() =>
        new(Guid.NewGuid(), "Entrevista técnica", null,
            InterviewType.Video, InterviewStage.Technical, 60, null, null);

    [Fact]
    public void ValidCommand_Passes()
    {
        _validator.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void EmptyTitle_Fails()
    {
        var result = _validator.TestValidate(ValidCommand() with { Title = "" });
        result.ShouldHaveValidationErrorFor(x => x.Title);
    }

    [Fact]
    public void ZeroDuration_Fails()
    {
        var result = _validator.TestValidate(ValidCommand() with { DurationMinutes = 0 });
        result.ShouldHaveValidationErrorFor(x => x.DurationMinutes);
    }
}

public class SubmitInterviewFeedbackValidatorTests
{
    private readonly SubmitInterviewFeedbackValidator _validator = new();

    private static SubmitInterviewFeedbackCommand ValidCommand() =>
        new(Guid.NewGuid(), Guid.NewGuid(), 4, 5, 4, 5, "Buen candidato", Recommendation.Hire);

    [Fact]
    public void ValidCommand_Passes()
    {
        _validator.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void EmptyReviewerId_Fails()
    {
        var result = _validator.TestValidate(ValidCommand() with { ReviewerId = Guid.Empty });
        result.ShouldHaveValidationErrorFor(x => x.ReviewerId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void ScoreOutOfRange_Fails(int score)
    {
        var result = _validator.TestValidate(ValidCommand() with { TechnicalScore = score });
        result.ShouldHaveValidationErrorFor(x => x.TechnicalScore);
    }

    [Fact]
    public void InvalidRecommendation_Fails()
    {
        var result = _validator.TestValidate(ValidCommand() with { Recommendation = (Recommendation)99 });
        result.ShouldHaveValidationErrorFor(x => x.Recommendation);
    }
}
