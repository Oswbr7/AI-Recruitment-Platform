namespace CandidateService.Application.Features.Notifications.Common;

public sealed class NotificationResponse
{
    public Guid Id { get; init; }

    public Guid? ApplicationId { get; init; }

    public string Type { get; init; } = string.Empty;

    public string Message { get; init; } = string.Empty;

    public bool IsRead { get; init; }

    public DateTime CreatedAt { get; init; }
}
