using EarnMate.Application.Models.DTO;
using Microsoft.Extensions.Logging;

namespace EarnMate.Application.Notifications;

public static class NotificationDeliveryExtensions
{
    /// <summary>
    /// Best-effort delivery after a business commit. Never throws to the caller.
    /// </summary>
    public static async Task TryDeliverAsync(
        this INotificationDeliveryService delivery,
        int recipientUserId,
        CreateNotificationRequest request,
        ILogger logger,
        CancellationToken cancellationToken = default
    )
    {
        if (recipientUserId <= 0 || request is null)
        {
            return;
        }

        try
        {
            await delivery.DeliverToUserAsync(recipientUserId, request, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Notification delivery failed for user {UserId} type {Type}",
                recipientUserId,
                request.Type
            );
        }
    }
}
