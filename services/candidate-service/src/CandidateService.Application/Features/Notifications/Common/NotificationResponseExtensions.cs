using CandidateService.Domain.Entities;

namespace CandidateService.Application.Features.Notifications.Common;

public static class NotificationResponseExtensions
{
    public static NotificationResponse ToResponse(this Notification notification)
    {
        return new NotificationResponse
        {
            Id = notification.Id,
            ApplicationId = notification.ApplicationId,
            Type = notification.Type,
            Message = notification.Message,
            IsRead = notification.IsRead,
            CreatedAt = notification.CreatedAt
        };
    }
}
