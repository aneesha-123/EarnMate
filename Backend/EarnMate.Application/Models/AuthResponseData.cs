namespace EarnMate.Application.Models;

public class AuthResponseData
{
    public int UserId { get; init; }
    public string ? Token { get; set; }
    public string? RefreshToken { get; set; }
    public string Role { get; init; } = string.Empty;
}
