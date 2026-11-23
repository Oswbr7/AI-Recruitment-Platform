using CandidateService.Domain.Repositories;
using MediatR;

namespace CandidateService.Application.Features.Notifications.MarkRead;

public sealed class MarkNotificationReadHandler
    : IRequestHandler<MarkNotificationReadCommand, bool>
{
    private readonly INotificationRepository _notifications;
    private readonly IUnitOfWork _unitOfWork;

    public MarkNotificationReadHandler(
        INotificationRepository notifications,
        IUnitOfWork unitOfWork)
    {
        _notifications = notifications;
        _unitOfWork = unitOfWork;
    }

    public async Task<bool> Handle(
        MarkNotificationReadCommand request,
        CancellationToken cancellationToken)
    {
        var notification = await _notifications.GetByIdAsync(request.Id, cancellationToken);

        if (notification is null || notification.UserId != request.UserId)
            return false;

        notification.MarkAsRead();

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return true;
    }
}

public sealed class MarkAllNotificationsReadHandler
    : IRequestHandler<MarkAllNotificationsReadCommand, int>
{
    private readonly INotificationRepository _notifications;
    private readonly IUnitOfWork _unitOfWork;

    public MarkAllNotificationsReadHandler(
        INotificationRepository notifications,
        IUnitOfWork unitOfWork)
    {
        _notifications = notifications;
        _unitOfWork = unitOfWork;
    }

    public async Task<int> Handle(
        MarkAllNotificationsReadCommand request,
        CancellationToken cancellationToken)
    {
        var unread = await _notifications.GetUnreadByUserIdAsync(request.UserId, cancellationToken);

        foreach (var notification in unread)
            notification.MarkAsRead();

        if (unread.Count > 0)
            await _unitOfWork.SaveChangesAsync(cancellationToken);

        return unread.Count;
    }
}
