using CompanyService.Application.Features.Companies.Contacts.AddContact;
using CompanyService.Application.Features.Companies.Contacts.UpdateContact;
using CompanyService.Application.Features.Companies.Update;
using CompanyService.Domain.Enums;
using CompanyService.Domain.Repositories;
using FluentValidation.TestHelper;
using Moq;

namespace CompanyService.Tests.Features.Companies.Validators;

public class UpdateCompanyValidatorTests
{
    private readonly Mock<ICompanyRepository> _companies = new();

    private UpdateCompanyValidator CreateValidator() =>
        new(_companies.Object);

    private static UpdateCompanyCommand ValidCommand() =>
        new(Guid.NewGuid(), "Acme Corp", Industry.Technology,
            null, null, null, null, null, null, null, null, null, null, null, null, null);

    [Fact]
    public void ValidCommand_Passes()
    {
        _companies.Setup(x => x.ExistsByTaxIdAsync(
                It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = CreateValidator().TestValidate(ValidCommand());
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void EmptyName_Fails()
    {
        var result = CreateValidator().TestValidate(ValidCommand() with { Name = "" });
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task DuplicateTaxId_ExcludingSelf_Fails()
    {
        // La regla async EXCLUYE a la propia empresa (command.Id) del chequeo.
        var command = ValidCommand() with { TaxId = "TAX-777" };
        _companies.Setup(x => x.ExistsByTaxIdAsync(
                "TAX-777", command.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await CreateValidator().TestValidateAsync(command);

        result.ShouldHaveValidationErrorFor(x => x.TaxId)
            .WithErrorMessage("A company with this Tax ID already exists.");
    }

    [Fact]
    public async Task OwnTaxId_Passes()
    {
        var command = ValidCommand() with { TaxId = "TAX-777" };
        _companies.Setup(x => x.ExistsByTaxIdAsync(
                "TAX-777", command.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await CreateValidator().TestValidateAsync(command);
        result.ShouldNotHaveValidationErrorFor(x => x.TaxId);
    }
}

public class ContactValidatorsTests
{
    [Fact]
    public void AddContact_Valid_Passes()
    {
        var result = new AddCompanyContactValidator()
            .TestValidate(new AddCompanyContactCommand(
                Guid.NewGuid(), "Ana", "García", "ana@example.com", null, "CTO", false));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void AddContact_InvalidEmail_Fails()
    {
        var result = new AddCompanyContactValidator()
            .TestValidate(new AddCompanyContactCommand(
                Guid.NewGuid(), "Ana", "García", "no-email", null, null, false));
        result.ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Fact]
    public void AddContact_EmptyFirstName_Fails()
    {
        var result = new AddCompanyContactValidator()
            .TestValidate(new AddCompanyContactCommand(
                Guid.NewGuid(), "", "García", "ana@example.com", null, null, false));
        result.ShouldHaveValidationErrorFor(x => x.FirstName);
    }

    [Fact]
    public void UpdateContact_Valid_Passes()
    {
        var result = new UpdateCompanyContactValidator()
            .TestValidate(new UpdateCompanyContactCommand(
                Guid.NewGuid(), "Ana", "García", "ana@example.com", null, "CTO", false));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void UpdateContact_EmptyLastName_Fails()
    {
        var result = new UpdateCompanyContactValidator()
            .TestValidate(new UpdateCompanyContactCommand(
                Guid.NewGuid(), "Ana", "", "ana@example.com", null, null, false));
        result.ShouldHaveValidationErrorFor(x => x.LastName);
    }
}
