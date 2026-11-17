namespace EarnMate.Application.Payments;

public sealed class WebhookClaimResult
{
    public required int EventId { get; init; }

    public required Guid ClaimToken { get; init; }

    public required DateTime ProcessingStartedAt { get; init; }

    public required DateTime LockedUntil { get; init; }

    public required int ProcessingAttempts { get; init; }

    public required string EventType { get; init; }

    /// <summary>True when this claim reclaimed an expired or null-lease Processing row.</summary>
    public bool WasReclaim { get; init; }

    /// <summary>
    /// After this claim, a processing failure must use permanent failure (attempt limit reached).
    /// </summary>
    public bool RequiresPermanentFailureOnError =>
        WebhookProcessingRetryPolicy.ResolveFailureDisposition(ProcessingAttempts)
        == WebhookFailureDisposition.Permanent;
}

public sealed class WebhookLeaseUpdateResult
{
    public required bool Succeeded { get; init; }

    public static WebhookLeaseUpdateResult Success() => new() { Succeeded = true };

    public static WebhookLeaseUpdateResult Rejected() => new() { Succeeded = false };
}

public sealed class WebhookExhaustionRecoveryResult
{
    public required IReadOnlyList<int> RecoveredEventIds { get; init; }

    public int RecoveredCount => RecoveredEventIds.Count;
}
