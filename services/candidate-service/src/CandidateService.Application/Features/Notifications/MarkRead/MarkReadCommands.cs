using MediatR;

namespace CandidateService.Application.Features.Notifications.MarkRead;

/// <summary>Marca una notificación como leída. true si era del usuario.</summary>
public sealed record MarkNotificationReadCommand(Guid Id, Guid UserId)
    : IRequest<bool>;

public sealed record MarkAllNotificationsReadCommand(Guid UserId)
    : IRequest<int>;
