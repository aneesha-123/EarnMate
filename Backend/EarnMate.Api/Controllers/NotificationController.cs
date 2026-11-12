using System.Security.Claims;
using Asp.Versioning;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/notifications")]
[Authorize]
public class NotificationController : ControllerBase
{
    private readonly INotificationService _notifications;
    private readonly INotificationDeliveryService _delivery;

    public NotificationController(
        INotificationService notifications,
        INotificationDeliveryService delivery
    )
    {
        _notifications = notifications;
        _delivery = delivery;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default
    )
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(ApiResponse<NotificationListResult>.Fail("Login is required."));
        }

        if (pageNumber < 1 || pageSize < 1)
        {
            return BadRequest(
                ApiResponse<NotificationListResult>.Fail(
                    "pageNumber and pageSize must be greater than zero."
                )
            );
        }

        var result = await _notifications.GetNotificationsAsync(
            userId,
            new NotificationListQuery { Page = pageNumber, PageSize = pageSize },
            cancellationToken
        );

        return Ok(ApiResponse<NotificationListResult>.Ok(result));
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> UnreadCount(CancellationToken cancellationToken = default)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var count = await _notifications.GetUnreadCountAsync(userId, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { unreadCount = count }));
    }

    [HttpPatch("{id:int}/read")]
    public async Task<IActionResult> MarkAsRead(int id, CancellationToken cancellationToken = default)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        if (id <= 0)
        {
            return BadRequest(ApiResponse<object>.Fail("Invalid notification id."));
        }

        var updated = await _notifications.MarkAsReadAsync(userId, id, cancellationToken);
        if (updated == 0)
        {
            return NotFound(ApiResponse<object>.Fail("Notification was not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id, isRead = true }, "Notification marked as read."));
    }

    [HttpPatch("read-all")]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken cancellationToken = default)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var updated = await _notifications.MarkAllAsReadAsync(userId, cancellationToken);
        return Ok(
            ApiResponse<object>.Ok(
                new { updated },
                updated == 0
                    ? "No unread notifications."
                    : "All notifications marked as read."
            )
        );
    }

    /// <summary>
    /// Development/test helper: persists + pushes a notification to the authenticated caller only.
    /// Does not accept a client-supplied recipient id.
    /// </summary>
    [HttpPost("test-push")]
    public async Task<IActionResult> TestPush(CancellationToken cancellationToken = default)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var payload = await _delivery.DeliverToUserAsync(
            userId,
            new CreateNotificationRequest
            {
                Title = "Test notification",
                Message = "SignalR delivery check for your account.",
                Type = "TestPush",
            },
            cancellationToken
        );

        if (payload is null)
        {
            return BadRequest(ApiResponse<object>.Fail("Test notification could not be created."));
        }

        return Ok(
            ApiResponse<NotificationRealtimeDto>.Ok(payload, "Test notification delivered.")
        );
    }

    private bool TryGetUserId(out int userId) =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}
