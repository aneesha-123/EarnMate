using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace EarnMate.Api.Hubs;

/// <summary>
/// Authenticated realtime channel for the caller's own notification inbox.
/// Server code pushes via IHubContext; clients must not invoke cross-user sends.
/// </summary>
[Authorize]
public class NotificationHub : Hub
{
    public override Task OnConnectedAsync()
    {
        // DefaultUserIdProvider reads ClaimTypes.NameIdentifier (JWT "sub" after inbound mapping).
        if (string.IsNullOrWhiteSpace(Context.UserIdentifier))
        {
            Context.Abort();
            return Task.CompletedTask;
        }

        return base.OnConnectedAsync();
    }
}
