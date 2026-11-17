namespace EarnMate.Application.Models.DTO;

/// <summary>
/// Hire outcome. Updated codes (preserved + extended):
/// 0 not found, 1 success, 2 invalid offer/state, 3 capacity full,
/// 4 not accepted, 5 no funded slot, 6 already hired, 7 student already hired on shift,
/// 8 concurrency conflict.
/// </summary>
public class CandidateHireResult
{
    public int Updated { get; init; }
    public decimal? EscrowAmount { get; init; }
    public int? ApplicationId { get; init; }
    public int? StudentUserId { get; init; }
    public int? ShiftId { get; init; }
    public int? PaymentId { get; init; }
    public int? SlotNumber { get; init; }
    public string? Error { get; init; }

    public bool IsConflict =>
        Updated is 3 or 5 or 6 or 7 or 8;

    public static CandidateHireResult NotFound() => new() { Updated = 0 };

    public static CandidateHireResult InvalidState(string? error = null) =>
        new() { Updated = 2, Error = error };

    public static CandidateHireResult CapacityFull() =>
        new()
        {
            Updated = 3,
            Error = "This shift already has enough students.",
        };

    public static CandidateHireResult NotAccepted() => new() { Updated = 4 };

    public static CandidateHireResult NoFundedSlot() =>
        new()
        {
            Updated = 5,
            Error = "No available funded payment slot for this shift.",
        };

    public static CandidateHireResult AlreadyHired() =>
        new()
        {
            Updated = 6,
            Error = "This application is already hired.",
        };

    public static CandidateHireResult StudentAlreadyHired() =>
        new()
        {
            Updated = 7,
            Error = "This student is already hired for this shift.",
        };

    public static CandidateHireResult ConcurrencyConflict() =>
        new()
        {
            Updated = 8,
            Error =
                "The application or payment slot was modified by another request. Refresh and try again.",
        };

    public static CandidateHireResult Ok(
        int applicationId,
        int studentUserId,
        int shiftId,
        int paymentId,
        int slotNumber,
        decimal escrowAmount
    ) =>
        new()
        {
            Updated = 1,
            ApplicationId = applicationId,
            StudentUserId = studentUserId,
            ShiftId = shiftId,
            PaymentId = paymentId,
            SlotNumber = slotNumber,
            EscrowAmount = escrowAmount,
        };
}
