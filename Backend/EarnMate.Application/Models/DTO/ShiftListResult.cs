namespace EarnMate.Application.Models.DTO;

public class ShiftListResult
{
    public int TotalCount { get; init; }
    public IReadOnlyList<ShiftListItem> Items { get; init; } = Array.Empty<ShiftListItem>();
}
