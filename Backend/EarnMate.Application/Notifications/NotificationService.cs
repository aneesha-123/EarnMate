using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Notification;

namespace EarnMate.Application.Notifications;

public class NotificationService : INotificationService
{
    private readonly INotificationRepository _notifications;

    public NotificationService(INotificationRepository notifications)
    {
        _notifications = notifications;
    }

    public async Task<NotificationListItem?> CreateNotificationAsync(
        int recipientUserId,
        CreateNotificationRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (recipientUserId <= 0 || request is null)
        {
            return null;
        }

        var title = request.Title?.Trim() ?? string.Empty;
        var message = request.Message?.Trim() ?? string.Empty;
        var type = request.Type?.Trim() ?? string.Empty;
        var referenceType = string.IsNullOrWhiteSpace(request.ReferenceType)
            ? null
            : request.ReferenceType.Trim();

        if (
            title.Length is 0 or > 200
            || message.Length is 0 or > 1000
            || type.Length is 0 or > 100
            || (referenceType?.Length ?? 0) > 100
        )
        {
            return null;
        }

        var entity = new Notification
        {
            UserId = recipientUserId,
            Title = title,
            Message = message,
            Type = type,
            ReferenceId = request.ReferenceId,
            ReferenceType = referenceType,
            IsRead = false,
            ReadAt = null,
            CreatedAt = DateTime.UtcNow,
        };

        await _notifications.AddAsync(entity, cancellationToken);
        await _notifications.SaveChangesAsync(cancellationToken);

        return ToItem(entity);
    }

    public Task<NotificationListResult> GetNotificationsAsync(
        int userId,
        NotificationListQuery query,
        CancellationToken cancellationToken = default
    )
    {
        if (userId <= 0)
        {
            return Task.FromResult(
                new NotificationListResult { TotalCount = 0, Items = Array.Empty<NotificationListItem>() }
            );
        }

        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 50 ? 20 : query.PageSize;

        return _notifications.GetPageForUserAsync(userId, page, pageSize, cancellationToken);
    }

    public Task<int> GetUnreadCountAsync(
        int userId,
        CancellationToken cancellationToken = default
    )
    {
        if (userId <= 0)
        {
            return Task.FromResult(0);
        }

        return _notifications.CountUnreadForUserAsync(userId, cancellationToken);
    }

    public Task<int> MarkAsReadAsync(
        int userId,
        int notificationId,
        CancellationToken cancellationToken = default
    )
    {
        if (userId <= 0 || notificationId <= 0)
        {
            return Task.FromResult(0);
        }

        return _notifications.MarkAsReadForUserAsync(userId, notificationId, cancellationToken);
    }

    public Task<int> MarkAllAsReadAsync(
        int userId,
        CancellationToken cancellationToken = default
    )
    {
        if (userId <= 0)
        {
            return Task.FromResult(0);
        }

        return _notifications.MarkAllAsReadForUserAsync(userId, cancellationToken);
    }

    private static NotificationListItem ToItem(Notification entity) =>
        new()
        {
            Id = entity.Id,
            Title = entity.Title,
            Message = entity.Message,
            Type = entity.Type,
            ReferenceId = entity.ReferenceId,
            ReferenceType = entity.ReferenceType,
            IsRead = entity.IsRead,
            ReadAt = entity.ReadAt,
            CreatedAt = entity.CreatedAt,
        };
}
