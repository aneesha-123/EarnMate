using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Payments;

public interface IPaymentService
{
    Task<PaymentOperationResult> CreateForSlotAsync(
        int employerUserId,
        CreatePaymentForSlotRequest request,
        CancellationToken cancellationToken = default
    );

    Task<PaymentResponse?> GetAsync(
        int employerUserId,
        int paymentId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<PaymentSummary>> ListByShiftAsync(
        int employerUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    );

    Task<PaymentOperationResult> CancelAsync(
        int employerUserId,
        int paymentId,
        CancellationToken cancellationToken = default
    );

    Task<CheckoutOperationResult> StartCheckoutAsync(
        int employerUserId,
        int paymentId,
        string idempotencyKey,
        CancellationToken cancellationToken = default
    );

    Task<PaymentOperationResult> VerifyPaymentAsync(
        int employerUserId,
        int paymentId,
        VerifyPaymentRequest request,
        CancellationToken cancellationToken = default
    );
}
