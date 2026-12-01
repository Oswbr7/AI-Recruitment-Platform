using CandidateService.Application.Features.Candidates.CreateMyProfile;
using CandidateService.Application.Features.Candidates.MoveStage;
using CandidateService.Application.Features.Candidates.Notes.AddCandidateNote;
using CandidateService.Application.Features.Candidates.Notes.UpdateCandidateNote;
using CandidateService.Application.Features.Candidates.Update;
using CandidateService.Domain.Enums;
using FluentValidation.TestHelper;

namespace CandidateService.Tests.Features.Candidates.Validators;

public class UpdateCandidateValidatorTests
{
    private readonly UpdateCandidateValidator _validator = new();

    private static UpdateCandidateCommand ValidCommand() =>
        new(Guid.NewGuid(), "María", "López", "maria@example.com",
            null, null, null, null, null, null, null, null, null, null, null, null);

    [Fact]
    public void ValidCommand_Passes()
    {
        _validator.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void InvalidEmail_Fails()
    {
        var result = _validator.TestValidate(ValidCommand() with { Email = "sin-arroba" });
        result.ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Fact]
    public void EmptyFirstName_Fails()
    {
        var result = _validator.TestValidate(ValidCommand() with { FirstName = "" });
        result.ShouldHaveValidationErrorFor(x => x.FirstName);
    }
}

public class MoveCandidateStageValidatorTests
{
    private readonly MoveCandidateStageValidator _validator = new();

    [Fact]
    public void ValidStage_Passes()
    {
        var result = _validator.TestValidate(
            new MoveCandidateStageCommand(Guid.NewGuid(), CandidateStage.Screening));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void InvalidStage_Fails()
    {
        var result = _validator.TestValidate(
            new MoveCandidateStageCommand(Guid.NewGuid(), (CandidateStage)99));
        result.ShouldHaveValidationErrorFor(x => x.Stage);
    }
}

public class NoteValidatorsTests
{
    [Fact]
    public void AddNote_ValidContent_Passes()
    {
        var result = new AddCandidateNoteValidator()
            .TestValidate(new AddCandidateNoteCommand(Guid.NewGuid(), "Nota de seguimiento"));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void AddNote_EmptyContent_Fails()
    {
        var result = new AddCandidateNoteValidator()
            .TestValidate(new AddCandidateNoteCommand(Guid.NewGuid(), ""));
        result.ShouldHaveValidationErrorFor(x => x.Content);
    }

    [Fact]
    public void AddNote_TooLong_Fails()
    {
        var result = new AddCandidateNoteValidator()
            .TestValidate(new AddCandidateNoteCommand(Guid.NewGuid(), new string('a', 2001)));
        result.ShouldHaveValidationErrorFor(x => x.Content);
    }

    [Fact]
    public void UpdateNote_ValidContent_Passes()
    {
        var result = new UpdateCandidateNoteValidator()
            .TestValidate(new UpdateCandidateNoteCommand(Guid.NewGuid(), "Nota actualizada"));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void UpdateNote_EmptyContent_Fails()
    {
        var result = new UpdateCandidateNoteValidator()
            .TestValidate(new UpdateCandidateNoteCommand(Guid.NewGuid(), ""));
        result.ShouldHaveValidationErrorFor(x => x.Content);
    }
}

public class CreateMyProfileValidatorTests
{
    private readonly CreateMyProfileValidator _validator = new();

    private static CreateMyProfileCommand ValidCommand() =>
        new(Guid.NewGuid(), "María", "López", "maria@example.com", null, null, null, null);

    [Fact]
    public void ValidCommand_Passes()
    {
        _validator.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void EmptyUserId_Fails()
    {
        var result = _validator.TestValidate(ValidCommand() with { UserId = Guid.Empty });
        result.ShouldHaveValidationErrorFor(x => x.UserId);
    }

    [Fact]
    public void InvalidEmail_Fails()
    {
        var result = _validator.TestValidate(ValidCommand() with { Email = "no-email" });
        result.ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Fact]
    public void EmptyLastName_Fails()
    {
        var result = _validator.TestValidate(ValidCommand() with { LastName = "" });
        result.ShouldHaveValidationErrorFor(x => x.LastName);
    }
}
