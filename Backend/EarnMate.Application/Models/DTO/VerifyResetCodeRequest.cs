namespace EarnMate.Application.Models.DTO;

public class VerifyResetCodeRequest
{
    public string Contact { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}
