namespace EarnMate.Application.Models.DTO;

public class NotificationListResult
{
    public int TotalCount { get; init; }

    public IReadOnlyList<NotificationListItem> Items { get; init; } = Array.Empty<NotificationListItem>();
}
