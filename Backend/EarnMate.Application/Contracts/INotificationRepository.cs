using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Notification;

namespace EarnMate.Application.Contracts;

public interface INotificationRepository : IRepository<Notification>
{
    Task<NotificationListResult> GetPageForUserAsync(
        int userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default
    );

    Task<int> CountUnreadForUserAsync(
        int userId,
        CancellationToken cancellationToken = default
    );

    Task<int> MarkAsReadForUserAsync(
        int userId,
        int notificationId,
        CancellationToken cancellationToken = default
    );

    Task<int> MarkAllAsReadForUserAsync(
        int userId,
        CancellationToken cancellationToken = default
    );
}
