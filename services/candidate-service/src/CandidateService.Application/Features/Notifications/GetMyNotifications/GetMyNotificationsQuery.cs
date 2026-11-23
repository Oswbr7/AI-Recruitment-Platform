using CandidateService.Application.Features.Notifications.Common;
using MediatR;

namespace CandidateService.Application.Features.Notifications.GetMyNotifications;

public sealed record MyNotificationsResponse(
    List<NotificationResponse> Items,
    int TotalCount,
    int UnreadCount);

public sealed record GetMyNotificationsQuery(
    Guid UserId,
    int Page = 1,
    int PageSize = 20
) : IRequest<MyNotificationsResponse>;
