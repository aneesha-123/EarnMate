using EarnMate.Application.Models.DTO;
using Microsoft.Extensions.Logging;

namespace EarnMate.Application.Notifications;

public class NotificationDeliveryService : INotificationDeliveryService
{
    private readonly INotificationService _notifications;
    private readonly INotificationRealtimePublisher _realtime;
    private readonly ILogger<NotificationDeliveryService> _logger;

    public NotificationDeliveryService(
        INotificationService notifications,
        INotificationRealtimePublisher realtime,
        ILogger<NotificationDeliveryService> logger
    )
    {
        _notifications = notifications;
        _realtime = realtime;
        _logger = logger;
    }

    public async Task<NotificationRealtimeDto?> DeliverToUserAsync(
        int recipientUserId,
        CreateNotificationRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (recipientUserId <= 0 || request is null)
        {
            return null;
        }

        // Persist first so inbox survives even if realtime push fails.
        var created = await _notifications.CreateNotificationAsync(
            recipientUserId,
            request,
            cancellationToken
        );
        if (created is null)
        {
            return null;
        }

        var payload = new NotificationRealtimeDto
        {
            Id = created.Id,
            Title = created.Title,
            Message = created.Message,
            Type = created.Type,
            ReferenceId = created.ReferenceId,
            ReferenceType = created.ReferenceType,
            IsRead = created.IsRead,
            CreatedAt = created.CreatedAt,
        };

        try
        {
            await _realtime.PublishToUserAsync(recipientUserId, payload, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Realtime push failed after persisting notification {NotificationId}",
                created.Id
            );
        }

        return payload;
    }
}
