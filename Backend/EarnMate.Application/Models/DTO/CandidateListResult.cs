namespace EarnMate.Application.Models.DTO;

public class CandidateListResult
{
    public int TotalCount { get; init; }
    public IReadOnlyList<CandidateListItem> Items { get; init; } = Array.Empty<CandidateListItem>();
}
