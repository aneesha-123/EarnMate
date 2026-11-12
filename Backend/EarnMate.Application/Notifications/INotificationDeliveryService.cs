using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Notifications;

public interface INotificationDeliveryService
{
    /// <summary>
    /// Persists an inbox row for a trusted server-side recipient id, then pushes SignalR.
    /// </summary>
    Task<NotificationRealtimeDto?> DeliverToUserAsync(
        int recipientUserId,
        CreateNotificationRequest request,
        CancellationToken cancellationToken = default
    );
}
