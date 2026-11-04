namespace EarnMate.Application.Models.DTO;

public class PasswordResetResult
{
    public bool Succeeded { get; init; }
    public string? Error { get; init; }
    public string? ResetToken { get; init; }
}
