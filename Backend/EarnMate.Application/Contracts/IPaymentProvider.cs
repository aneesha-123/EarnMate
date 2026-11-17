namespace EarnMate.Application.Contracts;

public interface IPaymentProvider
{
    string ProviderName { get; }

    string PublicKeyId { get; }

    Task<ProviderOrderCreateResult> CreateOrderAsync(
        ProviderOrderCreateRequest request,
        CancellationToken cancellationToken = default
    );

    Task<ProviderPaymentDetails?> FetchPaymentAsync(
        string providerPaymentId,
        CancellationToken cancellationToken = default
    );

    bool VerifyCheckoutSignature(
        string providerOrderId,
        string providerPaymentId,
        string signature,
        int? paymentAttemptId = null
    );

    /// <summary>
    /// Verifies Razorpay webhook HMAC using the configured webhook secret (not KeySecret)
    /// over the exact raw request body.
    /// </summary>
    bool VerifyWebhookSignature(string rawBody, string signature);

    /// <summary>
    /// Creates a provider transfer/payout. Implementations must not invent Route APIs;
    /// when transfers are not configured they return a conclusive failure without HTTP.
    /// </summary>
    Task<ProviderTransferCreateResult> CreateTransferAsync(
        ProviderTransferCreateRequest request,
        CancellationToken cancellationToken = default
    );

    Task<ProviderTransferDetails?> FetchTransferAsync(
        string providerTransferId,
        CancellationToken cancellationToken = default
    );
}

public sealed class ProviderTransferCreateRequest
{
    public required string ProviderPaymentId { get; init; }
    public required string ProviderAccountId { get; init; }
    public required long AmountSubunits { get; init; }
    public required string Currency { get; init; }
    public required string IdempotencyKey { get; init; }
    public IReadOnlyDictionary<string, string> Notes { get; init; } =
        new Dictionary<string, string>();
}

public sealed class ProviderTransferCreateResult
{
    public bool Succeeded { get; init; }
    public string? ProviderTransferId { get; init; }
    public long? AmountSubunits { get; init; }
    public string? Currency { get; init; }
    public string? ProviderTransferStatus { get; init; }
    public string? ProviderSettlementStatus { get; init; }
    public string? ErrorCode { get; init; }
    public string? ErrorMessage { get; init; }
    public bool IsAmbiguousFailure { get; init; }
}

public sealed class ProviderTransferDetails
{
    public required string ProviderTransferId { get; init; }
    public required string ProviderPaymentId { get; init; }
    public required long AmountSubunits { get; init; }
    public required string Currency { get; init; }
    public required string TransferStatus { get; init; }
    public string? SettlementStatus { get; init; }
}

public sealed class ProviderOrderCreateRequest
{
    public required long AmountSubunits { get; init; }
    public required string Currency { get; init; }
    public required string Receipt { get; init; }
    public IReadOnlyDictionary<string, string> Notes { get; init; } =
        new Dictionary<string, string>();
}

public sealed class ProviderOrderCreateResult
{
    public bool Succeeded { get; init; }
    public string? ProviderOrderId { get; init; }
    public long? AmountSubunits { get; init; }
    public string? Currency { get; init; }
    public string? ErrorCode { get; init; }
    public string? ErrorMessage { get; init; }

    /// <summary>
    /// True when the provider call timed out or failed without a conclusive outcome
    /// (order may or may not exist at the provider).
    /// </summary>
    public bool IsAmbiguousFailure { get; init; }
}

public sealed class ProviderPaymentDetails
{
    public required string ProviderPaymentId { get; init; }
    public required string ProviderOrderId { get; init; }
    public required long AmountSubunits { get; init; }
    public required string Currency { get; init; }
    public required string Status { get; init; }
    public required bool Captured { get; init; }
}
