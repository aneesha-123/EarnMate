namespace EarnMate.Application.Models.DTO;

public class CheckoutSessionResponse
{
    public int PaymentId { get; init; }
    public int PaymentAttemptId { get; init; }
    public string ProviderOrderId { get; init; } = string.Empty;
    public string RazorpayKeyId { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "INR";
    public string Status { get; init; } = string.Empty;
}

public class CheckoutOperationResult
{
    public bool Succeeded { get; init; }
    public bool NotFound { get; init; }
    public bool Conflict { get; init; }
    public string? Error { get; init; }
    public CheckoutSessionResponse? Data { get; init; }

    public static CheckoutOperationResult Fail(string error) =>
        new() { Succeeded = false, Error = error };

    public static CheckoutOperationResult Missing(string error) =>
        new()
        {
            Succeeded = false,
            NotFound = true,
            Error = error,
        };

    public static CheckoutOperationResult Conflicted(string error, CheckoutSessionResponse? data = null) =>
        new()
        {
            Succeeded = false,
            Conflict = true,
            Error = error,
            Data = data,
        };

    public static CheckoutOperationResult Ok(CheckoutSessionResponse data) =>
        new() { Succeeded = true, Data = data };
}
