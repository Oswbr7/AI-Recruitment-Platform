using CandidateService.Domain.Entities;
using CandidateService.Domain.Repositories;

namespace CandidateService.Application.Features.Applications.Common;

/// <summary>
/// Base de los handlers de transición de Applications: centraliza la
/// notificación al candidato. Se omite cuando el perfil no está vinculado a
/// un usuario (UserId null) — correcto por diseño. La notificación se
/// agrega al mismo UnitOfWork que el cambio de estado: atómico.
/// </summary>
public abstract class ApplicationTransitionHandlerBase
{
    private readonly ICandidateRepository _candidates;
    private readonly INotificationRepository _notifications;

    protected ApplicationTransitionHandlerBase(
        ICandidateRepository candidates,
        INotificationRepository notifications)
    {
        _candidates = candidates;
        _notifications = notifications;
    }

    protected async Task NotifyCandidateAsync(
        JobApplication application,
        CancellationToken cancellationToken)
    {
        var candidate = await _candidates.GetByIdAsync(
            application.CandidateId,
            cancellationToken);

        if (candidate?.UserId is not Guid recipient)
            return;

        await _notifications.AddAsync(
            Notification.Create(
                recipient,
                application.Id,
                Notification.ApplicationStatusChanged,
                $"Your application status changed to '{application.Status}'."),
            cancellationToken);
    }
}
