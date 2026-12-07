using BuildingBlocks.Application.Common.Errors;
using CandidateService.Application.Features.Applications.Common;
using CandidateService.Domain.Repositories;
using MediatR;

namespace CandidateService.Application.Features.Applications.Withdraw;

public sealed class WithdrawApplicationHandler
    : ApplicationTransitionHandlerBase,
      IRequestHandler<WithdrawApplicationCommand, ApplicationResponse?>
{
    private readonly IJobApplicationRepository _applications;
    private readonly IUnitOfWork _unitOfWork;

    public WithdrawApplicationHandler(
        IJobApplicationRepository applications,
        IUnitOfWork unitOfWork,
        ICandidateRepository candidates,
        INotificationRepository notifications,
        BuildingBlocks.Application.Observability.BusinessMetrics? metrics = null)
        : base(candidates, notifications, metrics)
    {
        _applications = applications;
        _unitOfWork = unitOfWork;
    }

    public async Task<ApplicationResponse?> Handle(
        WithdrawApplicationCommand request,
        CancellationToken cancellationToken)
    {
        var application = await _applications.GetByIdAsync(request.Id, cancellationToken);

        if (application is null)
            return null;

        // Propiedad: un Candidate solo se retira de lo suyo (auditoría de
        // permisos 2026-12-01); los managers pueden retirar en gestión.
        if (!request.IsManager)
        {
            var own = await Candidates.GetByUserIdAsync(request.UserId, cancellationToken);

            if (own is null || own.Id != application.CandidateId)
                throw new DomainException(ApplicationErrors.NotOwnApplication);
        }

        application.Withdraw();

        await _applications.UpdateAsync(application, cancellationToken);

        RecordTransition(application);

        await NotifyCandidateAsync(application, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return application.ToResponse();
    }
}
