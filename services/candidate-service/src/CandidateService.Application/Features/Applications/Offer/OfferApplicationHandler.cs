using BuildingBlocks.Application.Common.Errors;
using CandidateService.Application.Features.Applications.Common;
using CandidateService.Domain.Entities;
using CandidateService.Domain.Repositories;
using MediatR;
using OfferEntity = CandidateService.Domain.Entities.Offer;

namespace CandidateService.Application.Features.Applications.Offer;

public sealed class OfferApplicationHandler
    : ApplicationTransitionHandlerBase,
      IRequestHandler<OfferApplicationCommand, ApplicationResponse?>
{
    public static readonly TimeSpan DefaultValidity = TimeSpan.FromDays(7);

    private readonly IJobApplicationRepository _applications;
    private readonly IOfferRepository _offers;
    private readonly IUnitOfWork _unitOfWork;

    public OfferApplicationHandler(
        IJobApplicationRepository applications,
        IOfferRepository offers,
        IUnitOfWork unitOfWork,
        ICandidateRepository candidates,
        INotificationRepository notifications,
        BuildingBlocks.Application.Observability.BusinessMetrics? metrics = null)
        : base(candidates, notifications, metrics)
    {
        _applications = applications;
        _offers = offers;
        _unitOfWork = unitOfWork;
    }

    public async Task<ApplicationResponse?> Handle(
        OfferApplicationCommand request,
        CancellationToken cancellationToken)
    {
        var application = await _applications.GetByIdAsync(request.Id, cancellationToken);

        if (application is null)
            return null;

        // Unicidad de la oferta activa: la aplica el handler (una UNIQUE
        // filtrada no se puede confiar con EF InMemory en tests).
        var active = await _offers.GetActiveByApplicationIdAsync(
            application.Id,
            cancellationToken);

        if (active is not null)
            throw new DomainException(ApplicationErrors.OfferAlreadyActive);

        var now = DateTime.UtcNow;

        application.Offer();

        var offer = OfferEntity.Create(
            application.Id,
            request.SalaryAmount,
            request.SalaryCurrency,
            request.ExpiresAt ?? now.Add(DefaultValidity),
            request.Message,
            now);

        await _offers.AddAsync(offer, cancellationToken);

        await _applications.UpdateAsync(application, cancellationToken);

        RecordTransition(application);

        await NotifyCandidateAsync(application, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return application.ToResponse();
    }
}
