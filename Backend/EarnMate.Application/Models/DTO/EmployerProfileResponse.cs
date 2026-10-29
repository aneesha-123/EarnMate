namespace EarnMate.Application.Models.DTO;

public class EmployerProfileResponse
{
    public string BusinessName { get; init; } = string.Empty;
    public string OwnerName { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string? Phone { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public string HubName { get; init; } = string.Empty;
    public string PanNumber { get; init; } = string.Empty;
}
