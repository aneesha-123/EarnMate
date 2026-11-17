using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Payments;

public interface IStudentPaymentAccountService
{
    Task<StudentPaymentAccountResponse> GetMyAccountAsync(
        int studentUserId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Starts Razorpay Route composite linked-account onboarding for the authenticated student.
    /// Never accepts a client-supplied ProviderAccountId.
    /// </summary>
    Task<StudentPayoutOnboardingResult> StartOnboardingAsync(
        int studentUserId,
        StudentPayoutOnboardingRequest request,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Retries onboarding after a rejected/failed current account, or re-submits when no account exists.
    /// </summary>
    Task<StudentPayoutOnboardingResult> RetryOnboardingAsync(
        int studentUserId,
        StudentPayoutOnboardingRequest request,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Fetches provider status for the student's current linked account and updates local status.
    /// </summary>
    Task<StudentPayoutOnboardingResult> SyncMyAccountStatusAsync(
        int studentUserId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Applies verified Route product/account webhook events by provider linked-account id.
    /// </summary>
    Task<WebhookEventHandleResult> ApplyProviderRouteAccountEventAsync(
        string? providerAccountId,
        string eventType,
        CancellationToken cancellationToken = default
    );
}
