namespace EarnMate.Application.Models.DTO;

public class EmployerShiftSummary
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public string Location { get; init; } = string.Empty;
    public int HourlyRateAmount { get; init; }
    public decimal? EscrowAmount { get; init; }
    public DateTime StartsAt { get; init; }
    public string Status { get; init; } = string.Empty;
}
