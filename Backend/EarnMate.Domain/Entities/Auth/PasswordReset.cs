namespace EarnMate.Domain.Entities.Auth;

public class PasswordReset
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string CodeHash { get; set; } = string.Empty;
    public string? ResetTokenHash { get; set; }
    public bool CodeVerified { get; set; }
    public int AttemptCount { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime CreateAt { get; set; }
    public DateTime? UsedAt { get; set; }
}
