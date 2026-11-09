namespace EarnMate.Application.Models.DTO;

public class CandidateQrResult
{
    // False when the student is hired but no QR has been saved yet.
    public bool Generated { get; init; }
    // True only on the request that inserted the row. View QR and repeats are false.
    public bool Created { get; init; }
    // Random check-in secret. Null until a QR exists. Not a student id or shift id.
    public string? Token { get; init; }
    // Shown under the image. Not encoded inside the QR.
    public string StudentName { get; init; } = string.Empty;
    public string ShiftTitle { get; init; } = string.Empty;
}

public enum CandidateQrIssueStatus
{
    Ready = 1,
    // Application is missing or belongs to another employer.
    Missing = 0,
    // Student has not been hired, so the wage is not locked.
    NotHired = 2,
}
