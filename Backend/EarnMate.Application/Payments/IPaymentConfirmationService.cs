using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Payments;

/// <summary>
/// Authoritative captured-payment confirmation shared by browser verification and future webhook processing.
/// Does not perform checkout or webhook signature checks; does not use HTTP/JWT context.
/// </summary>
public interface IPaymentConfirmationService
{
    Task<PaymentOperationResult> ConfirmCapturedPaymentAsync(
        ConfirmCapturedPaymentCommand command,
        CancellationToken cancellationToken = default
    );
}
