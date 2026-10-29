namespace EarnMate.Application.Models.DTO;

public class SaveShiftResult
{
    public bool Succeeded { get; init; }
    public bool NotFound { get; init; }
    public string? Error { get; init; }
    public ShiftResponse? Data { get; init; }

    public static SaveShiftResult Fail(string error) => new() { Succeeded = false, Error = error };

    public static SaveShiftResult Missing(string error) =>
        new()
        {
            Succeeded = false,
            NotFound = true,
            Error = error,
        };

    public static SaveShiftResult Ok(ShiftResponse data) => new() { Succeeded = true, Data = data };
}
