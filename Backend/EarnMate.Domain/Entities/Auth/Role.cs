namespace EarnMate.Domain.Entities.Auth;

public class Role
{
    public int Id { get; set; }
    public string Name { get; set; }

    public RoleModeEnum Mode { get; set; }

    // Navigation Property one to Many 

    public ICollection<User> Users { get; set; } = new List<User>();
}
