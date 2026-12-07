using FluentValidation;

namespace CandidateService.Application.Features.Applications.RespondToOffer;

public sealed class RespondToOfferValidator : AbstractValidator<RespondToOfferCommand>
{
    public RespondToOfferValidator()
    {
        RuleFor(x => x.ApplicationId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();
    }
}
