namespace EarnMate.Domain.Entities.Payment;

/// <summary>
/// One provider transfer attempt for a funded student slot.
/// TransferStatus is request/processing state; SettlementStatus is separate bank settlement state.
/// </summary>
public class Transfer
{
    public int Id { get; set; }

    public int PaymentId { get; set; }

    public int StudentPaymentAccountId { get; set; }

    public string Provider { get; set; } = string.Empty;

    public string? ProviderTransferId { get; set; }

    public string IdempotencyKey { get; set; } = string.Empty;

    public int AttemptNumber { get; set; }

    public decimal Amount { get; set; }

    public string Currency { get; set; } = "INR";

    public TransferStatus TransferStatus { get; set; }

    public SettlementStatus SettlementStatus { get; set; }

    public string? FailureCode { get; set; }

    public string? FailureReason { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? InitiatedAt { get; set; }

    public DateTime? SettledAt { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Payment Payment { get; set; } = null!;

    public StudentPaymentAccount StudentPaymentAccount { get; set; } = null!;
}
