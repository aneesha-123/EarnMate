using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Notifications;

public interface INotificationRealtimePublisher
{
    /// <summary>
    /// Pushes <c>ReceiveNotification</c> to every connection for the given user id
    /// (must match JWT <c>sub</c> / SignalR UserIdentifier).
    /// </summary>
    Task PublishToUserAsync(
        int recipientUserId,
        NotificationRealtimeDto notification,
        CancellationToken cancellationToken = default
    );
}
