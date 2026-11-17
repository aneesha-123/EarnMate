namespace EarnMate.Application.Contracts;

/// <summary>
/// Provider-facing Route linked-account operations verified against
/// https://razorpay.com/docs/api/payments/route/ (POST/GET /v2/accounts).
/// </summary>
public interface IRazorpayRouteAccountClient
{
    bool IsConfigured { get; }

    Task<ProviderLinkedAccountCreateResult> CreateCompositeLinkedAccountAsync(
        ProviderLinkedAccountCreateRequest request,
        CancellationToken cancellationToken = default
    );

    Task<ProviderLinkedAccountDetails?> FetchLinkedAccountAsync(
        string providerAccountId,
        CancellationToken cancellationToken = default
    );
}

public sealed class ProviderLinkedAccountCreateRequest
{
    public required string ReferenceId { get; init; }
    public required string LegalBusinessName { get; init; }
    public required string Email { get; init; }
    public required string Phone { get; init; }
    public required string IdempotencyKey { get; init; }

    /// <summary>Verified composite settlement method: bank_account (Test Mode safe) or upi (live only per docs).</summary>
    public required string SettlementMethod { get; init; }

    public string? BankAccountNumber { get; init; }
    public string? BankIfsc { get; init; }
    public string? BankBeneficiaryName { get; init; }
    public string? UpiVpa { get; init; }
    public string? UpiBeneficiaryName { get; init; }

    public IReadOnlyDictionary<string, string> Notes { get; init; } =
        new Dictionary<string, string>();
}

public sealed class ProviderLinkedAccountCreateResult
{
    public bool Succeeded { get; init; }
    public bool IsAmbiguousFailure { get; init; }
    public string? ErrorCode { get; init; }
    public string? ErrorMessage { get; init; }
    public ProviderLinkedAccountDetails? Account { get; init; }
}

public sealed class ProviderLinkedAccountDetails
{
    public required string ProviderAccountId { get; init; }
    public string? ReferenceId { get; init; }
    public string? AccountStatus { get; init; }
    public string? ProviderProductId { get; init; }
    public string? ProductActivationStatus { get; init; }
    public string? Email { get; init; }
    public string? Phone { get; init; }
    public string? LegalBusinessName { get; init; }
}
