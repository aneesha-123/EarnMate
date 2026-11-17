namespace EarnMate.Application.Payments;

/// <summary>
/// Bounded webhook processing retry / lease policy (Phase 3B.2).
/// <list type="bullet">
/// <item>Max claim attempts: 5 (<see cref="MaxAttempts"/>) — authoritative; repository must not exceed this.</item>
/// <item>Lease duration: 5 minutes (<see cref="LeaseMinutes"/>).</item>
/// <item>
/// After a retryable failure when ProcessingAttempts is N, next claim is gated by LockedUntil:
/// N=1 → 1m, N=2 → 2m, N=3 → 4m, N=4 → 8m. N≥5 → terminal (no retryable Failed; use permanent / exhaustion recovery).
/// </item>
/// </list>
/// </summary>
public static class WebhookProcessingRetryPolicy
{
    public const int MaxAttempts = 5;

    public const int LeaseMinutes = 5;

    public const string ExhaustionFailureReason =
        "Maximum processing attempts exhausted; event marked Ignored.";

    /// <summary>
    /// Delay before a Failed event with the given attempt count becomes claimable again.
    /// Returns null when the attempt must be treated as terminal (no retryable failure).
    /// </summary>
    public static int? GetRetryDelayMinutes(int processingAttempts)
    {
        return processingAttempts switch
        {
            1 => 1,
            2 => 2,
            3 => 4,
            4 => 8,
            _ => null,
        };
    }

    public static bool IsTerminalAttempt(int processingAttempts) =>
        processingAttempts >= MaxAttempts || GetRetryDelayMinutes(processingAttempts) is null;

    /// <summary>
    /// Guidance for Phase 3B.3 orchestrators after a claimed attempt fails.
    /// </summary>
    public static WebhookFailureDisposition ResolveFailureDisposition(int processingAttemptsAfterClaim) =>
        IsTerminalAttempt(processingAttemptsAfterClaim)
            ? WebhookFailureDisposition.Permanent
            : WebhookFailureDisposition.Retryable;

    public static bool IsRetryableFailureClass(WebhookFailureClass failureClass) =>
        failureClass == WebhookFailureClass.Retryable;

    public static bool IsPermanentFailureClass(WebhookFailureClass failureClass) =>
        failureClass == WebhookFailureClass.Permanent;
}

public enum WebhookFailureClass
{
    Retryable = 1,
    Permanent = 2,
}

/// <summary>
/// How a post-claim processing failure should be recorded (orchestrator guidance).
/// </summary>
public enum WebhookFailureDisposition
{
    /// <summary>Record Failed with backoff; event remains claimable after LockedUntil.</summary>
    Retryable = 1,

    /// <summary>Record Ignored via permanent failure; do not use retryable Failed.</summary>
    Permanent = 2,
}
