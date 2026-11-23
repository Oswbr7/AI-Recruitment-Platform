using CandidateService.Application.Features.Applications.Common;
using CandidateService.Domain.Repositories;
using MediatR;

namespace CandidateService.Application.Features.Applications.Offer;

public sealed class OfferApplicationHandler
    : ApplicationTransitionHandlerBase,
      IRequestHandler<OfferApplicationCommand, ApplicationResponse?>
{
    private readonly IJobApplicationRepository _applications;
    private readonly IUnitOfWork _unitOfWork;

    public OfferApplicationHandler(
        IJobApplicationRepository applications,
        IUnitOfWork unitOfWork,
        ICandidateRepository candidates,
        INotificationRepository notifications)
        : base(candidates, notifications)
    {
        _applications = applications;
        _unitOfWork = unitOfWork;
    }

    public async Task<ApplicationResponse?> Handle(
        OfferApplicationCommand request,
        CancellationToken cancellationToken)
    {
        var application = await _applications.GetByIdAsync(request.Id, cancellationToken);

        if (application is null)
            return null;

        application.Offer();

        await _applications.UpdateAsync(application, cancellationToken);

        await NotifyCandidateAsync(application, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return application.ToResponse();
    }
}
