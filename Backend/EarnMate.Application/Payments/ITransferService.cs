using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Payments;

public interface ITransferService
{
    Task<PayoutEligibilityResponse> CheckEligibilityAsync(
        int paymentId,
        int? actingStudentUserId,
        int? actingEmployerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default
    );

    Task<TransferOperationResult> CreateAsync(
        int paymentId,
        string idempotencyKey,
        bool isAdmin,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Employer-initiated payout for a payment the employer owns.
    /// Reuses the same reservation + provider path as Admin create.
    /// </summary>
    Task<TransferOperationResult> CreateForEmployerAsync(
        int employerUserId,
        int paymentId,
        string idempotencyKey,
        CancellationToken cancellationToken = default
    );

    Task<TransferResponse?> GetForStudentAsync(
        int studentUserId,
        int transferId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<TransferResponse>> ListForStudentAsync(
        int studentUserId,
        CancellationToken cancellationToken = default
    );

    Task<TransferOperationResult> SyncAsync(
        int transferId,
        bool isAdmin,
        CancellationToken cancellationToken = default
    );

    Task<TransferOperationResult> RetryFailedAsync(
        int paymentId,
        string idempotencyKey,
        bool isAdmin,
        CancellationToken cancellationToken = default
    );

    Task<WebhookEventHandleResult> ApplyProviderTransferEventAsync(
        string? providerTransferId,
        string eventType,
        CancellationToken cancellationToken = default
    );
}
