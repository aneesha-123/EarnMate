using EarnMate.Domain.Entities.Auth;

namespace EarnMate.Domain.Entities.Payment;

/// <summary>
/// Student's linked provider account history. Older accounts are retained; IsCurrent marks the active one.
/// </summary>
public class StudentPaymentAccount
{
    public int Id { get; set; }

    public int StudentUserId { get; set; }

    public string Provider { get; set; } = string.Empty;

    /// <summary>Safe public provider account id (e.g. linked account id). Never store secrets here.</summary>
    public string ProviderAccountId { get; set; } = string.Empty;

    /// <summary>
    /// Partner reference_id sent to Razorpay Route composite create (unique per merchant).
    /// Used for idempotent onboarding; never a client-invented provider account id.
    /// </summary>
    public string? OnboardingReferenceId { get; set; }

    /// <summary>Route product configuration id (acc_prd_…) when returned by the provider.</summary>
    public string? ProviderProductId { get; set; }

    /// <summary>
    /// Last known Route product activation_status from provider
    /// (requested / under_review / needs_clarification / activated / suspended).
    /// </summary>
    public string? ProviderActivationStatus { get; set; }

    /// <summary>Safe, non-sensitive failure/clarification summary from provider.</summary>
    public string? FailureReason { get; set; }

    public DateTime? LastSyncedAt { get; set; }

    public StudentPaymentAccountStatus AccountStatus { get; set; }

    public bool IsCurrent { get; set; }

    public DateTime? ActivatedAt { get; set; }

    public DateTime? DeactivatedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public User StudentUser { get; set; } = null!;
}
