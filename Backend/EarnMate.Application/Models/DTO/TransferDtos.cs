namespace EarnMate.Application.Models.DTO;

public sealed class StudentPaymentAccountResponse
{
    public int? AccountId { get; init; }
    public string Provider { get; init; } = "Razorpay";
    public string? AccountStatus { get; init; }
    public bool IsCurrent { get; init; }
    public bool IsReadyForPayout { get; init; }
    public bool OnboardingEnabled { get; init; }
    public string Message { get; init; } = string.Empty;
    public DateTime? ActivatedAt { get; init; }

    /// <summary>Masked provider account id for display only. Never the raw id.</summary>
    public string? MaskedProviderAccountId { get; init; }

    public DateTime? UpdatedAt { get; init; }

    public string? ProviderActivationStatus { get; init; }

    public string? FailureReason { get; init; }

    public DateTime? LastSyncedAt { get; init; }
}

public sealed class PayoutEligibilityResponse
{
    public int PaymentId { get; init; }
    public bool IsEligible { get; init; }
    public bool TransfersFeatureEnabled { get; init; }
    public decimal PaymentAmount { get; init; }
    public decimal RemainingPayoutAmount { get; init; }
    public string Currency { get; init; } = "INR";
    public string PaymentStatus { get; init; } = string.Empty;
    public IReadOnlyList<string> BlockingReasons { get; init; } = Array.Empty<string>();
}

public sealed class TransferResponse
{
    public int TransferId { get; init; }
    public int PaymentId { get; init; }
    public int AttemptNumber { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "INR";
    public string TransferStatus { get; init; } = string.Empty;
    public string SettlementStatus { get; init; } = string.Empty;
    public string? ProviderTransferId { get; init; }
    public string? FailureCode { get; init; }
    public string? FailureReason { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
    public DateTime? InitiatedAt { get; init; }
    public DateTime? SettledAt { get; init; }
}

public sealed class TransferOperationResult
{
    public bool Succeeded { get; init; }
    public bool NotFound { get; init; }
    public bool Conflict { get; init; }
    public bool FeatureDisabled { get; init; }
    public string? Error { get; init; }
    public TransferResponse? Data { get; init; }
    public PayoutEligibilityResponse? Eligibility { get; init; }

    public static TransferOperationResult Ok(TransferResponse data) =>
        new() { Succeeded = true, Data = data };

    public static TransferOperationResult Fail(string error) =>
        new() { Succeeded = false, Error = error };

    public static TransferOperationResult Missing(string error) =>
        new()
        {
            Succeeded = false,
            NotFound = true,
            Error = error,
        };

    public static TransferOperationResult Conflicted(string error, TransferResponse? data = null) =>
        new()
        {
            Succeeded = false,
            Conflict = true,
            Error = error,
            Data = data,
        };

    public static TransferOperationResult Disabled(string error) =>
        new()
        {
            Succeeded = false,
            FeatureDisabled = true,
            Error = error,
        };
}

public sealed class CreateTransferRequest
{
    public int PaymentId { get; init; }
}
