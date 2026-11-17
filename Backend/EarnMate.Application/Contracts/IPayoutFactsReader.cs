namespace EarnMate.Application.Contracts;

/// <summary>
/// Read-only hire/attendance facts for payout eligibility (ShiftApplication is SQL-only).
/// </summary>
public interface IPayoutFactsReader
{
    Task<PayoutApplicationFacts?> GetApplicationFactsAsync(
        int applicationId,
        CancellationToken cancellationToken = default
    );

    Task<PayoutAttendanceFacts?> GetAttendanceByApplicationAsync(
        int applicationId,
        CancellationToken cancellationToken = default
    );
}

public sealed class PayoutApplicationFacts
{
    public int ApplicationId { get; init; }
    public int ShiftId { get; init; }
    public int StudentUserId { get; init; }
    public byte Status { get; init; }
    public DateTime? HiredAt { get; init; }
    public bool ShiftExists { get; init; }
}

public sealed class PayoutAttendanceFacts
{
    public int ApplicationId { get; init; }
    public DateTime? CheckedInAt { get; init; }
    public DateTime? CheckedOutAt { get; init; }

    public bool WorkCompleted => CheckedInAt is not null && CheckedOutAt is not null;
}
