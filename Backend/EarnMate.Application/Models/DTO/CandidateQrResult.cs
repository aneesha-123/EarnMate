namespace EarnMate.Application.Models.DTO;

public class CandidateQrResult
{
    public bool Generated { get; init; }
    public bool Created { get; init; }
    public string? Token { get; init; }
    public string StudentName { get; init; } = string.Empty;
    public string ShiftTitle { get; init; } = string.Empty;
}

public enum CandidateQrIssueStatus
{
    Ready = 1,
    Missing = 0,
    NotHired = 2,
}
