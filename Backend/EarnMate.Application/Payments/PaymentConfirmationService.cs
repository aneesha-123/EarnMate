using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Payment;
using Microsoft.Extensions.Logging;

namespace EarnMate.Application.Payments;

public class PaymentConfirmationService : IPaymentConfirmationService
{
    private readonly IPaymentRepository _payments;
    private readonly IPaymentAttemptRepository _attempts;
    private readonly IPaymentProvider _provider;
    private readonly ILogger<PaymentConfirmationService> _logger;

    public PaymentConfirmationService(
        IPaymentRepository payments,
        IPaymentAttemptRepository attempts,
        IPaymentProvider provider,
        ILogger<PaymentConfirmationService> logger
    )
    {
        _payments = payments;
        _attempts = attempts;
        _provider = provider;
        _logger = logger;
    }

    public async Task<PaymentOperationResult> ConfirmCapturedPaymentAsync(
        ConfirmCapturedPaymentCommand command,
        CancellationToken cancellationToken = default
    )
    {
        if (command.PaymentId <= 0 || command.PaymentAttemptId <= 0)
        {
            return PaymentOperationResult.Fail("Payment and attempt identifiers are required.");
        }

        if (string.IsNullOrWhiteSpace(command.ProviderPaymentId))
        {
            return PaymentOperationResult.Fail("Provider payment id is required.");
        }

        if (string.IsNullOrWhiteSpace(command.ProviderOrderId))
        {
            return PaymentOperationResult.Fail("Provider order id is required.");
        }

        var providerPaymentId = command.ProviderPaymentId.Trim();
        var providerOrderId = command.ProviderOrderId.Trim();

        var payment = await _payments.GetByIdAsync(command.PaymentId, cancellationToken);
        if (payment is null)
        {
            return PaymentOperationResult.Missing("Payment was not found.");
        }

        var attempt = await _attempts.GetByIdAsync(command.PaymentAttemptId, cancellationToken);
        if (attempt is null)
        {
            return PaymentOperationResult.Fail("Payment attempt was not found.");
        }

        if (attempt.PaymentId != payment.Id)
        {
            return PaymentOperationResult.Fail(
                "Payment attempt does not belong to the specified payment."
            );
        }

        if (
            !string.Equals(
                attempt.Provider,
                _provider.ProviderName,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return PaymentOperationResult.Fail(
                $"Confirmation is only supported for {_provider.ProviderName} attempts."
            );
        }

        if (
            string.IsNullOrWhiteSpace(attempt.ProviderOrderId)
            || !string.Equals(attempt.ProviderOrderId, providerOrderId, StringComparison.Ordinal)
        )
        {
            return PaymentOperationResult.Fail(
                "Provider order id does not match the payment attempt."
            );
        }

        if (payment.Status == PaymentStatus.Funded)
        {
            return await EvaluateAlreadyFundedAsync(
                payment,
                providerPaymentId,
                cancellationToken
            );
        }

        if (payment.Status != PaymentStatus.AwaitingProviderConfirmation)
        {
            return PaymentOperationResult.Fail(
                $"Confirmation is only available when payment status is AwaitingProviderConfirmation (current: {payment.Status})."
            );
        }

        if (PaymentAttemptConfirmationEligibility.IsTerminalRejection(attempt.Status))
        {
            return PaymentOperationResult.Fail(
                $"This payment attempt cannot be confirmed (status: {attempt.Status})."
            );
        }

        if (PaymentAttemptConfirmationEligibility.IsAlreadySucceeded(attempt.Status))
        {
            if (
                !string.IsNullOrWhiteSpace(attempt.ProviderPaymentId)
                && !string.Equals(
                    attempt.ProviderPaymentId,
                    providerPaymentId,
                    StringComparison.Ordinal
                )
            )
            {
                return PaymentOperationResult.Conflicted(
                    "This attempt is already linked to a different provider payment."
                );
            }

            // Same provider payment already on a Succeeded attempt — still require capture proof
            // before repairing an inconsistent Payment that is not yet Funded.
        }
        else if (!PaymentAttemptConfirmationEligibility.CanReceiveNewCapture(attempt.Status))
        {
            return PaymentOperationResult.Fail(
                $"This payment attempt cannot be confirmed (status: {attempt.Status})."
            );
        }

        if (
            !string.IsNullOrWhiteSpace(attempt.ProviderPaymentId)
            && !string.Equals(
                attempt.ProviderPaymentId,
                providerPaymentId,
                StringComparison.Ordinal
            )
        )
        {
            return PaymentOperationResult.Conflicted(
                "This attempt is already linked to a different provider payment."
            );
        }

        var byProviderPayment = await _attempts.GetByProviderPaymentIdAsync(
            _provider.ProviderName,
            providerPaymentId,
            cancellationToken
        );
        if (byProviderPayment is not null && byProviderPayment.Id != attempt.Id)
        {
            return PaymentOperationResult.Conflicted(
                "This provider payment is already linked to another attempt."
            );
        }

        ProviderPaymentDetails? providerPayment;
        try
        {
            providerPayment = await _provider.FetchPaymentAsync(
                providerPaymentId,
                cancellationToken
            );
        }
        catch (InvalidOperationException ex)
        {
            return PaymentOperationResult.Fail(ex.Message);
        }

        if (providerPayment is null)
        {
            return PaymentOperationResult.Fail(
                "Provider payment could not be fetched. Payment was not marked Funded."
            );
        }

        if (
            !string.Equals(
                providerPayment.ProviderPaymentId,
                providerPaymentId,
                StringComparison.Ordinal
            )
        )
        {
            return PaymentOperationResult.Fail(
                "Fetched provider payment id does not match the requested provider payment."
            );
        }

        if (
            !string.Equals(
                providerPayment.ProviderOrderId,
                providerOrderId,
                StringComparison.Ordinal
            )
        )
        {
            return PaymentOperationResult.Fail(
                "Provider payment does not belong to the expected order."
            );
        }

        var expectedSubunits = decimal.ToInt64(
            decimal.Round(payment.Amount * 100m, 0, MidpointRounding.AwayFromZero)
        );
        if (providerPayment.AmountSubunits != expectedSubunits)
        {
            return PaymentOperationResult.Fail("Provider payment amount does not match.");
        }

        if (
            !string.Equals(
                providerPayment.Currency,
                payment.Currency,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return PaymentOperationResult.Fail("Provider payment currency does not match.");
        }

        if (
            !providerPayment.Captured
            && !string.Equals(
                providerPayment.Status,
                "captured",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return PaymentOperationResult.Fail(
                $"Provider payment is not captured (status: {providerPayment.Status})."
            );
        }

        var now = DateTime.UtcNow;
        attempt.ProviderPaymentId = providerPaymentId;
        attempt.Status = PaymentAttemptStatus.Succeeded;
        attempt.UpdatedAt = now;
        payment.Status = PaymentStatus.Funded;
        payment.PaidAt = now;
        payment.UpdatedAt = now;
        if (string.IsNullOrWhiteSpace(payment.Provider))
        {
            payment.Provider = _provider.ProviderName;
        }

        var save = await _payments.TrySaveChangesAsync(cancellationToken);
        switch (save.Outcome)
        {
            case PaymentSaveOutcome.Succeeded:
                _logger.LogInformation(
                    "Payment {PaymentId} funded via attempt {AttemptId} provider payment {ProviderPaymentId}",
                    payment.Id,
                    attempt.Id,
                    providerPaymentId
                );
                return PaymentOperationResult.Ok(ToResponse(payment));

            case PaymentSaveOutcome.UniqueConstraintViolation:
                return await ResolveAfterUniqueConflictAsync(
                    command.PaymentId,
                    providerPaymentId,
                    cancellationToken
                );

            case PaymentSaveOutcome.ConcurrencyConflict:
                return await ResolveAfterConcurrencyConflictAsync(
                    command.PaymentId,
                    providerPaymentId,
                    cancellationToken
                );

            default:
                throw save.Exception
                    ?? new InvalidOperationException("Payment confirmation could not be saved.");
        }
    }

    private async Task<PaymentOperationResult> EvaluateAlreadyFundedAsync(
        Payment payment,
        string providerPaymentId,
        CancellationToken cancellationToken
    )
    {
        var fundedAttempts =
            await _attempts.ListByPaymentIdAsync(payment.Id, cancellationToken)
            ?? Array.Empty<PaymentAttempt>();
        var matching = fundedAttempts.FirstOrDefault(row =>
            string.Equals(row.ProviderPaymentId, providerPaymentId, StringComparison.Ordinal)
        );
        if (matching is not null)
        {
            return PaymentOperationResult.Ok(ToResponse(payment));
        }

        return PaymentOperationResult.Conflicted(
            "This payment is already funded with a different provider payment.",
            ToResponse(payment)
        );
    }

    private async Task<PaymentOperationResult> ResolveAfterConcurrencyConflictAsync(
        int paymentId,
        string providerPaymentId,
        CancellationToken cancellationToken
    )
    {
        _logger.LogWarning(
            "Concurrency conflict while confirming payment {PaymentId}; reloading for idempotency check",
            paymentId
        );

        var reloaded = await _payments.GetByIdAsync(paymentId, cancellationToken);
        if (reloaded is null)
        {
            return PaymentOperationResult.Fail(
                "Payment was modified by another request. Refresh and verify again."
            );
        }

        if (reloaded.Status == PaymentStatus.Funded)
        {
            var funded = await EvaluateAlreadyFundedAsync(
                reloaded,
                providerPaymentId,
                cancellationToken
            );
            if (funded.Succeeded)
            {
                return funded;
            }

            return funded;
        }

        return PaymentOperationResult.Fail(
            "Payment was modified by another request. Refresh and verify again."
        );
    }

    private async Task<PaymentOperationResult> ResolveAfterUniqueConflictAsync(
        int paymentId,
        string providerPaymentId,
        CancellationToken cancellationToken
    )
    {
        var reloaded = await _payments.GetByIdAsync(paymentId, cancellationToken);
        if (reloaded is not null && reloaded.Status == PaymentStatus.Funded)
        {
            var funded = await EvaluateAlreadyFundedAsync(
                reloaded,
                providerPaymentId,
                cancellationToken
            );
            if (funded.Succeeded)
            {
                return funded;
            }
        }

        return PaymentOperationResult.Conflicted(
            "This provider payment could not be linked due to a uniqueness conflict."
        );
    }

    private static PaymentResponse ToResponse(Payment payment) =>
        new()
        {
            Id = payment.Id,
            ShiftId = payment.ShiftId,
            EmployerUserId = payment.EmployerUserId,
            StudentUserId = payment.StudentUserId,
            ApplicationId = payment.ApplicationId,
            SlotNumber = payment.SlotNumber,
            Amount = payment.Amount,
            Currency = payment.Currency,
            Provider = payment.Provider,
            Status = payment.Status,
            CreatedAt = payment.CreatedAt,
            UpdatedAt = payment.UpdatedAt,
            PaidAt = payment.PaidAt,
        };
}
