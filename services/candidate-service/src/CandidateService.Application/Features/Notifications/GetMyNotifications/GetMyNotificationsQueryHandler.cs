using CandidateService.Application.Features.Notifications.Common;
using CandidateService.Domain.Repositories;
using MediatR;

namespace CandidateService.Application.Features.Notifications.GetMyNotifications;

public sealed class GetMyNotificationsQueryHandler
    : IRequestHandler<GetMyNotificationsQuery, MyNotificationsResponse>
{
    private readonly INotificationRepository _notifications;

    public GetMyNotificationsQueryHandler(INotificationRepository notifications)
    {
        _notifications = notifications;
    }

    public async Task<MyNotificationsResponse> Handle(
        GetMyNotificationsQuery request,
        CancellationToken cancellationToken)
    {
        var (items, totalCount, unreadCount) = await _notifications.GetByUserIdAsync(
            request.UserId,
            request.Page,
            request.PageSize,
            cancellationToken);

        return new MyNotificationsResponse(
            items.Select(x => x.ToResponse()).ToList(),
            totalCount,
            unreadCount);
    }
}
