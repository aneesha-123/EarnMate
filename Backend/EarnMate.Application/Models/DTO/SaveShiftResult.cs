namespace EarnMate.Application.Models.DTO;

public class SaveShiftResult
{
    public bool Succeeded { get; init; }
    public bool NotFound { get; init; }
    public bool Conflict { get; init; }
    public string? Error { get; init; }
    public ShiftResponse? Data { get; init; }

    /// <summary>
    /// Required slot numbers that are missing a Funded payment with PaidAt (publish conflicts only).
    /// </summary>
    public IReadOnlyList<int>? UnfundedSlots { get; init; }

    public static SaveShiftResult Fail(string error) => new() { Succeeded = false, Error = error };

    public static SaveShiftResult Missing(string error) =>
        new()
        {
            Succeeded = false,
            NotFound = true,
            Error = error,
        };

    public static SaveShiftResult Conflicted(string error) =>
        new()
        {
            Succeeded = false,
            Conflict = true,
            Error = error,
        };

    public static SaveShiftResult ConflictedUnfunded(string error, IReadOnlyList<int> unfundedSlots) =>
        new()
        {
            Succeeded = false,
            Conflict = true,
            Error = error,
            UnfundedSlots = unfundedSlots,
        };

    public static SaveShiftResult Ok(ShiftResponse data) => new() { Succeeded = true, Data = data };
}
