namespace EarnMate.Application.Models.DTO;

public class StudentApplicationListResult
{
    public int TotalCount { get; init; }
    public IReadOnlyList<StudentApplicationListItem> Items { get; init; } =
        Array.Empty<StudentApplicationListItem>();
}
