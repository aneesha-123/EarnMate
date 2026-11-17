namespace EarnMate.Domain.Entities.Payment;

/// <summary>Full or partial refund against a funded Payment. Totals enforced in application transactions.</summary>
public class Refund
{
    public int Id { get; set; }

    public int PaymentId { get; set; }

    public string Provider { get; set; } = string.Empty;

    public string? ProviderRefundId { get; set; }

    public string IdempotencyKey { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public string Currency { get; set; } = "INR";

    public RefundStatus Status { get; set; }

    public string? Reason { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? ProcessedAt { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Payment Payment { get; set; } = null!;
}
