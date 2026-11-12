using EarnMate.Api.Hubs;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace EarnMate.Api.Notifications;

public class NotificationRealtimePublisher : INotificationRealtimePublisher
{
    public const string ReceiveNotificationEvent = "ReceiveNotification";

    private readonly IHubContext<NotificationHub> _hub;

    public NotificationRealtimePublisher(IHubContext<NotificationHub> hub)
    {
        _hub = hub;
    }

    public Task PublishToUserAsync(
        int recipientUserId,
        NotificationRealtimeDto notification,
        CancellationToken cancellationToken = default
    )
    {
        if (recipientUserId <= 0 || notification is null)
        {
            return Task.CompletedTask;
        }

        // Clients.User targets every connection whose UserIdentifier equals this string
        // (JWT sub / NameIdentifier). Recipients are never taken from hub client invokes.
        return _hub
            .Clients.User(recipientUserId.ToString())
            .SendAsync(ReceiveNotificationEvent, notification, cancellationToken);
    }
}
