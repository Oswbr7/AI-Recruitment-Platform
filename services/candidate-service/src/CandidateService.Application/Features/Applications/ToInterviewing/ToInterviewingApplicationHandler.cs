using CandidateService.Application.Features.Applications.Common;
using CandidateService.Domain.Repositories;
using MediatR;

namespace CandidateService.Application.Features.Applications.ToInterviewing;

public sealed class ToInterviewingApplicationHandler
    : ApplicationTransitionHandlerBase,
      IRequestHandler<ToInterviewingApplicationCommand, ApplicationResponse?>
{
    private readonly IJobApplicationRepository _applications;
    private readonly IUnitOfWork _unitOfWork;

    public ToInterviewingApplicationHandler(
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
        ToInterviewingApplicationCommand request,
        CancellationToken cancellationToken)
    {
        var application = await _applications.GetByIdAsync(request.Id, cancellationToken);

        if (application is null)
            return null;

        application.MoveToInterviewing();

        await _applications.UpdateAsync(application, cancellationToken);

        RecordTransition(application);

        await NotifyCandidateAsync(application, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return application.ToResponse();
    }
}
