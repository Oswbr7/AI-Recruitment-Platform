using BuildingBlocks.Application.Common.Errors;
using CandidateService.Application.Features.Applications.Common;
using CandidateService.Domain.Repositories;
using MediatR;

namespace CandidateService.Application.Features.Applications.GetApplicationOffer;

public sealed class GetApplicationOfferQueryHandler
    : IRequestHandler<GetApplicationOfferQuery, OfferResponse?>
{
    private readonly IJobApplicationRepository _applications;
    private readonly ICandidateRepository _candidates;
    private readonly IOfferRepository _offers;

    public GetApplicationOfferQueryHandler(
        IJobApplicationRepository applications,
        ICandidateRepository candidates,
        IOfferRepository offers)
    {
        _applications = applications;
        _candidates = candidates;
        _offers = offers;
    }

    public async Task<OfferResponse?> Handle(
        GetApplicationOfferQuery request,
        CancellationToken cancellationToken)
    {
        if (!request.IsManager)
        {
            // Propiedad: el Candidate solo ve ofertas de sus aplicaciones.
            var candidate = await _candidates.GetByUserIdAsync(
                request.UserId,
                cancellationToken);

            var application = await _applications.GetByIdAsync(
                request.ApplicationId,
                cancellationToken);

            if (application is null)
                return null;

            if (candidate is null || candidate.Id != application.CandidateId)
                throw new DomainException(ApplicationErrors.NotOfferOwner);
        }

        var offer = await _offers.GetLatestByApplicationIdAsync(
            request.ApplicationId,
            cancellationToken);

        return offer?.ToResponse();
    }
}
