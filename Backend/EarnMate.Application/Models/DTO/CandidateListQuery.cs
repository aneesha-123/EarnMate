namespace EarnMate.Application.Models.DTO;

public class CandidateListQuery
{
    public string? Status { get; init; }
    public string? Keyword { get; init; }
    public int? CollegeId { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 5;
}
