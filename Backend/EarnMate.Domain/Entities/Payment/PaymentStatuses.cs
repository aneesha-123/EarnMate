namespace EarnMate.Domain.Entities.Payment;

/// <summary>Logical funding status for one student slot. Distinct from attempt/transfer/refund statuses.</summary>
public enum PaymentStatus
{
    Pending = 1,
    AwaitingProviderConfirmation = 2,
    Funded = 3,
    PartiallyRefunded = 4,
    Refunded = 5,
    Cancelled = 6,
    Failed = 7,
}

/// <summary>Status of a single checkout/order attempt. Timeout is not the same as Failed.</summary>
public enum PaymentAttemptStatus
{
    Created = 1,
    Pending = 2,
    Succeeded = 3,
    Failed = 4,
    TimedOut = 5,
    Cancelled = 6,
}

/// <summary>Provider linked-account lifecycle for a student. Distinct from EarnMate user IsActive.</summary>
public enum StudentPaymentAccountStatus
{
    Created = 1,
    PendingActivation = 2,
    Active = 3,
    Inactive = 4,
    Suspended = 5,
    Rejected = 6,
}

/// <summary>Provider transfer request lifecycle. Distinct from bank SettlementStatus.</summary>
public enum TransferStatus
{
    Created = 1,
    Initiated = 2,
    Processing = 3,
    Succeeded = 4,
    Failed = 5,
    Reversed = 6,
    Cancelled = 7,
}

/// <summary>Bank/settlement outcome where the provider exposes it separately from transfer acceptance.</summary>
public enum SettlementStatus
{
    NotStarted = 1,
    Pending = 2,
    Settled = 3,
    Failed = 4,
    NotApplicable = 5,
}

public enum RefundStatus
{
    Created = 1,
    Pending = 2,
    Processed = 3,
    Failed = 4,
    Cancelled = 5,
}

public enum PaymentWebhookProcessingStatus
{
    Received = 1,
    SignatureInvalid = 2,
    Processing = 3,
    Processed = 4,
    Failed = 5,
    Ignored = 6,
}
