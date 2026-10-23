namespace EarnMate.Domain.Entities.Employer;

public class EmployerProfile
{
    public int UserId { get; set; }
    public string BusinessName { get; set; } = string.Empty;
    public int BusinessCategoryId { get; set; }
    public int HubId { get; set; }
    public string PanNumber { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public bool AcceptedTerms { get; set; }
}
