using FluentValidation.TestHelper;
using JobService.Application.Features.Jobs.Update;
using JobService.Domain.Enums;

namespace JobService.Tests.Features.Jobs.Update;

public class UpdateJobValidatorTests
{
    private readonly UpdateJobValidator _validator = new();

    private static UpdateJobCommand ValidCommand() =>
        new(Guid.NewGuid(), "Backend Developer", "Descripción", "Engineering", "Guadalajara",
            EmploymentType.FullTime, ExperienceLevel.MidLevel, RemoteType.Remote,
            3000, 5000, "USD", null);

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
    public void TitleLongerThan150_Fails()
    {
        var result = _validator.TestValidate(ValidCommand() with { Title = new string('a', 151) });
        result.ShouldHaveValidationErrorFor(x => x.Title);
    }

    [Fact]
    public void InvalidEmploymentType_Fails()
    {
        var result = _validator.TestValidate(ValidCommand() with { EmploymentType = (EmploymentType)99 });
        result.ShouldHaveValidationErrorFor(x => x.EmploymentType);
    }
}
