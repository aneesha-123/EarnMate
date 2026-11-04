namespace EarnMate.Application.Models.DTO;

public class ResetPasswordRequest
{
    public string ResetToken { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
}
