namespace EarnMate.Application.Models.DTO;

/// <summary>
/// Locked ShiftApplication + Shift facts for atomic hire + payment slot allocation.
/// </summary>
public sealed class HireLockContext
{
    public int ApplicationId { get; init; }
    public int ShiftId { get; init; }
    public int StudentUserId { get; init; }
    public byte ApplicationStatus { get; init; }
    public DateTime? AcceptedAt { get; init; }
    public int StudentsNeeded { get; init; }
    public int ShiftStatus { get; init; }
    public DateTime StartsAt { get; init; }
    public DateTime EndsAt { get; init; }
    public int HourlyRateAmount { get; init; }
}
