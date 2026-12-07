using BuildingBlocks.Application.Observability;
using CandidateService.Domain.Entities;
using CandidateService.Domain.Repositories;

namespace CandidateService.Application.Features.Applications.Common;

/// <summary>
/// Base de los handlers de transición de Applications: centraliza la
/// notificación al candidato y la métrica de transición. Se omite la
/// notificación cuando el perfil no está vinculado a un usuario (UserId
/// null) — correcto por diseño; la MÉTRICA sí cuenta siempre. La
/// notificación se agrega al mismo UnitOfWork que el cambio de estado:
/// atómico.
///
/// metrics es opcional solo para no acoplar los tests unitarios (que
/// construyen los handlers a mano); la DI siempre lo resuelve.
/// </summary>
public abstract class ApplicationTransitionHandlerBase
{
    private readonly ICandidateRepository _candidates;
    private readonly INotificationRepository _notifications;
    private readonly BusinessMetrics? _metrics;

    protected ApplicationTransitionHandlerBase(
        ICandidateRepository candidates,
        INotificationRepository notifications,
        BusinessMetrics? metrics = null)
    {
        _candidates = candidates;
        _notifications = notifications;
        _metrics = metrics;
    }

    /// <summary>Candidatos: lo usan los handlers que validan propiedad (withdraw).</summary>
    protected ICandidateRepository Candidates => _candidates;

    /// <summary>Cuenta la transición del pipeline (métrica de negocio OTel).</summary>
    protected void RecordTransition(JobApplication application) =>
        _metrics?.ApplicationTransitioned(application.Status.ToString());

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
