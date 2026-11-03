namespace EarnMate.Application.Models.DTO;

public class ShiftListQuery
{
    public string? Keyword { get; init; }
    public int? HubId { get; init; }
    public int? BusinessCategoryId { get; init; }
    public int? MinRate { get; init; }
    public int? MaxRate { get; init; }
    public string? Window { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 5;
    public int StudentUserId { get; init; }
}
