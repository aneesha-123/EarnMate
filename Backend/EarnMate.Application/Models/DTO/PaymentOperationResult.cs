namespace EarnMate.Application.Models.DTO;

public class PaymentOperationResult
{
    public bool Succeeded { get; init; }
    public bool NotFound { get; init; }
    public bool Conflict { get; init; }
    public string? Error { get; init; }
    public PaymentResponse? Data { get; init; }

    public static PaymentOperationResult Fail(string error) =>
        new() { Succeeded = false, Error = error };

    public static PaymentOperationResult Missing(string error) =>
        new()
        {
            Succeeded = false,
            NotFound = true,
            Error = error,
        };

    public static PaymentOperationResult Conflicted(string error, PaymentResponse? data = null) =>
        new()
        {
            Succeeded = false,
            Conflict = true,
            Error = error,
            Data = data,
        };

    public static PaymentOperationResult Ok(PaymentResponse data) =>
        new() { Succeeded = true, Data = data };
}
