using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Notification;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories;

public class NotificationRepository : Repository<Notification>, INotificationRepository
{
    public NotificationRepository(EarnMateDbContext db)
        : base(db) { }

    public async Task<NotificationListResult> GetPageForUserAsync(
        int userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default
    )
    {
        var query = Set.AsNoTracking().Where(row => row.UserId == userId);

        var totalCount = await query.CountAsync(cancellationToken);
        if (totalCount == 0)
        {
            return new NotificationListResult
            {
                TotalCount = 0,
                Items = Array.Empty<NotificationListItem>(),
            };
        }

        var items = await query
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(row => new NotificationListItem
            {
                Id = row.Id,
                Title = row.Title,
                Message = row.Message,
                Type = row.Type,
                ReferenceId = row.ReferenceId,
                ReferenceType = row.ReferenceType,
                IsRead = row.IsRead,
                ReadAt = row.ReadAt,
                CreatedAt = row.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        return new NotificationListResult { TotalCount = totalCount, Items = items };
    }

    public Task<int> CountUnreadForUserAsync(
        int userId,
        CancellationToken cancellationToken = default
    )
    {
        return Set.AsNoTracking()
            .CountAsync(row => row.UserId == userId && !row.IsRead, cancellationToken);
    }

    public Task<int> MarkAsReadForUserAsync(
        int userId,
        int notificationId,
        CancellationToken cancellationToken = default
    )
    {
        var readAt = DateTime.UtcNow;

        // Ownership-only filter so re-marking an already-read item stays idempotent.
        return Set.Where(row => row.Id == notificationId && row.UserId == userId)
            .ExecuteUpdateAsync(
                updates =>
                    updates
                        .SetProperty(row => row.IsRead, true)
                        .SetProperty(row => row.ReadAt, readAt),
                cancellationToken
            );
    }

    public Task<int> MarkAllAsReadForUserAsync(
        int userId,
        CancellationToken cancellationToken = default
    )
    {
        var readAt = DateTime.UtcNow;

        return Set.Where(row => row.UserId == userId && !row.IsRead)
            .ExecuteUpdateAsync(
                updates =>
                    updates
                        .SetProperty(row => row.IsRead, true)
                        .SetProperty(row => row.ReadAt, readAt),
                cancellationToken
            );
    }
}
