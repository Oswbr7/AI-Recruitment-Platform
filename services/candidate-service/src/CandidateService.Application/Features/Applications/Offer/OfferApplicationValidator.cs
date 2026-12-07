using FluentValidation;

namespace CandidateService.Application.Features.Applications.Offer;

public sealed class OfferApplicationValidator : AbstractValidator<OfferApplicationCommand>
{
    public OfferApplicationValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();

        RuleFor(x => x.SalaryAmount)
            .GreaterThanOrEqualTo(0)
            .When(x => x.SalaryAmount.HasValue);

        RuleFor(x => x.SalaryCurrency)
            .Length(3)
            .When(x => !string.IsNullOrWhiteSpace(x.SalaryCurrency));

        // Sin expiración explícita el handler aplica el default (7 días).
        RuleFor(x => x.ExpiresAt)
            .GreaterThan(DateTime.UtcNow)
            .When(x => x.ExpiresAt.HasValue);

        RuleFor(x => x.Message)
            .MaximumLength(2000);
    }
}
