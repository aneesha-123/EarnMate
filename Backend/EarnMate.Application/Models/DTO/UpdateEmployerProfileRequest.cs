namespace EarnMate.Application.Models.DTO;

public class UpdateEmployerProfileRequest
{
    public string BusinessName { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public int BusinessCategoryId { get; set; }
    public int HubId { get; set; }
    public string PanNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
}

public class UpdateEmployerProfileResult
{
    public bool Succeeded { get; init; }
    public string? Error { get; init; }
    public EmployerProfileResponse? Profile { get; init; }
}
