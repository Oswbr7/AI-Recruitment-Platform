using CandidateService.Domain.Entities;

namespace CandidateService.Domain.Repositories;

public interface INotificationRepository
{
    Task AddAsync(Notification notification, CancellationToken cancellationToken);

    Task<Notification?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<(List<Notification> Items, int TotalCount, int UnreadCount)> GetByUserIdAsync(
        Guid userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    /// <summary>No-terminal-unread de la bandeja (marcar-todas provider-agnóstico).</summary>
    Task<List<Notification>> GetUnreadByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken);
}
