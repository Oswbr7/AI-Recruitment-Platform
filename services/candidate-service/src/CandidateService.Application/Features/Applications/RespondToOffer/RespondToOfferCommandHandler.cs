using BuildingBlocks.Application.Common.Errors;
using CandidateService.Application.Features.Applications.Common;
using CandidateService.Domain.Repositories;
using MediatR;

namespace CandidateService.Application.Features.Applications.RespondToOffer;

public sealed class RespondToOfferCommandHandler
    : IRequestHandler<RespondToOfferCommand, OfferResponse?>
{
    private readonly IJobApplicationRepository _applications;
    private readonly ICandidateRepository _candidates;
    private readonly IOfferRepository _offers;
    private readonly IUnitOfWork _unitOfWork;

    public RespondToOfferCommandHandler(
        IJobApplicationRepository applications,
        ICandidateRepository candidates,
        IOfferRepository offers,
        IUnitOfWork unitOfWork)
    {
        _applications = applications;
        _candidates = candidates;
        _offers = offers;
        _unitOfWork = unitOfWork;
    }

    public async Task<OfferResponse?> Handle(
        RespondToOfferCommand request,
        CancellationToken cancellationToken)
    {
        var application = await _applications.GetByIdAsync(
            request.ApplicationId,
            cancellationToken);

        if (application is null)
            return null;

        // Propiedad: solo el dueño del perfil responde ofertas de sus
        // aplicaciones (mismo criterio que /mine y /candidates/me).
        var candidate = await _candidates.GetByUserIdAsync(
            request.UserId,
            cancellationToken);

        if (candidate is null || candidate.Id != application.CandidateId)
            throw new DomainException(ApplicationErrors.NotOfferOwner);

        var offer = await _offers.GetActiveByApplicationIdAsync(
            application.Id,
            cancellationToken);

        if (offer is null)
            throw new DomainException(ApplicationErrors.OfferNotFound);

        var now = DateTime.UtcNow;

        if (request.Accept)
            offer.Accept(now);
        else
            offer.Decline(now);

        await _offers.UpdateAsync(offer, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return offer.ToResponse();
    }
}
