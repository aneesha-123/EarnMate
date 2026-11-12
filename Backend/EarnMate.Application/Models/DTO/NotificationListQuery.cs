namespace EarnMate.Application.Models.DTO;

public class NotificationListQuery
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}
