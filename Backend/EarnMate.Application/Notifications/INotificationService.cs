using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Notifications;

public interface INotificationService
{
    Task<NotificationListItem?> CreateNotificationAsync(
        int recipientUserId,
        CreateNotificationRequest request,
        CancellationToken cancellationToken = default
    );

    Task<NotificationListResult> GetNotificationsAsync(
        int userId,
        NotificationListQuery query,
        CancellationToken cancellationToken = default
    );

    Task<int> GetUnreadCountAsync(
        int userId,
        CancellationToken cancellationToken = default
    );

    Task<int> MarkAsReadAsync(
        int userId,
        int notificationId,
        CancellationToken cancellationToken = default
    );

    Task<int> MarkAllAsReadAsync(
        int userId,
        CancellationToken cancellationToken = default
    );
}
