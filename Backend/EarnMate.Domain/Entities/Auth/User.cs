namespace EarnMate.Domain.Entities.Auth;

public class User
{

    public int Id { get; set; }

    // Foreign Key
    public int RoleId { get; set; }

    // Navigation Property one to one object

    public Role Role { get; set; } = null!;

    public string? Email { get; set; }

    public string? PhoneE164 { get; set; }

    public string PasswordHash { get; set; } = string.Empty;

    public string Locale { get; set; } = "en";

    public bool IsActive { get; set; } = true;

    public DateTime? LastLoginAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
