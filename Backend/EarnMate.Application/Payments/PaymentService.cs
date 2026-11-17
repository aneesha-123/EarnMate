using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Domain.Entities.Shift;
using Microsoft.Extensions.Logging;

namespace EarnMate.Application.Payments;

public class PaymentService : IPaymentService
{
    private const string DefaultProvider = "Razorpay";
    private const int ProviderMaxLength = 50;

    private readonly IPaymentRepository _payments;
    private readonly IPaymentAttemptRepository _attempts;
    private readonly IShiftRepository _shifts;
    private readonly IPaymentProvider _provider;
    private readonly IPaymentConfirmationService _confirmation;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(
        IPaymentRepository payments,
        IPaymentAttemptRepository attempts,
        IShiftRepository shifts,
        IPaymentProvider provider,
        IPaymentConfirmationService confirmation,
        ILogger<PaymentService> logger
    )
    {
        _payments = payments;
        _attempts = attempts;
        _shifts = shifts;
        _provider = provider;
        _confirmation = confirmation;
        _logger = logger;
    }

    public async Task<PaymentOperationResult> CreateForSlotAsync(
        int employerUserId,
        CreatePaymentForSlotRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var shift = await _shifts.FindForEmployerAsync(
            request.ShiftId,
            employerUserId,
            cancellationToken
        );
        if (shift is null)
        {
            return PaymentOperationResult.Missing("Shift was not found.");
        }

        if (shift.Status != ShiftStatus.Draft)
        {
            return PaymentOperationResult.Fail("Payments can only be created for draft shifts.");
        }

        if (request.SlotNumber < 1 || request.SlotNumber > shift.StudentsNeeded)
        {
            return PaymentOperationResult.Fail("Slot number is outside shift capacity.");
        }

        var hourlyAmount = await _shifts.GetHourlyRateAmountAsync(
            shift.HourlyRateId,
            cancellationToken
        );
        if (hourlyAmount <= 0)
        {
            return PaymentOperationResult.Fail("Hourly rate was not found.");
        }

        var hours = (decimal)(shift.EndsAt - shift.StartsAt).TotalHours;
        if (hours <= 0)
        {
            return PaymentOperationResult.Fail("Shift end must be after the start.");
        }

        var amount = decimal.Round(hours * hourlyAmount, 2, MidpointRounding.AwayFromZero);
        if (amount <= 0)
        {
            return PaymentOperationResult.Fail("Payment amount must be greater than zero.");
        }

        var providerResult = ResolveProvider(request.Provider);
        if (providerResult.Error is not null)
        {
            return PaymentOperationResult.Fail(providerResult.Error);
        }

        var provider = providerResult.Provider!;

        var existing = await _payments.GetByShiftAndSlotAsync(
            shift.Id,
            request.SlotNumber,
            cancellationToken
        );

        if (existing is not null)
        {
            return await HandleExistingSlotPaymentAsync(
                existing,
                amount,
                provider,
                cancellationToken
            );
        }

        var now = DateTime.UtcNow;
        var payment = new Payment
        {
            ShiftId = shift.Id,
            EmployerUserId = shift.EmployerUserId,
            StudentUserId = null,
            ApplicationId = null,
            SlotNumber = request.SlotNumber,
            Amount = amount,
            Currency = "INR",
            Provider = provider,
            Status = PaymentStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now,
            PaidAt = null,
        };

        await _payments.AddAsync(payment, cancellationToken);
        var save = await _payments.TrySaveChangesAsync(cancellationToken);
        switch (save.Outcome)
        {
            case PaymentSaveOutcome.Succeeded:
                break;

            case PaymentSaveOutcome.UniqueConstraintViolation:
                _logger.LogWarning(
                    save.Exception,
                    "Duplicate slot payment for shift {ShiftId} slot {SlotNumber}",
                    shift.Id,
                    request.SlotNumber
                );
                return await ConflictForExistingSlotAsync(
                    shift.Id,
                    request.SlotNumber,
                    cancellationToken
                );

            case PaymentSaveOutcome.ConcurrencyConflict:
                _logger.LogWarning(
                    save.Exception,
                    "Concurrency conflict creating payment for shift {ShiftId} slot {SlotNumber}",
                    shift.Id,
                    request.SlotNumber
                );
                return PaymentOperationResult.Fail("Payment was modified by another request.");

            default:
                _logger.LogError(
                    save.Exception,
                    "Unexpected database error creating payment for shift {ShiftId} slot {SlotNumber}",
                    shift.Id,
                    request.SlotNumber
                );
                throw save.Exception
                    ?? new InvalidOperationException("Payment could not be saved.");
        }

        _logger.LogInformation(
            "Created payment {PaymentId} for shift {ShiftId} slot {SlotNumber}",
            payment.Id,
            payment.ShiftId,
            payment.SlotNumber
        );

        return PaymentOperationResult.Ok(ToResponse(payment));
    }

    public async Task<PaymentResponse?> GetAsync(
        int employerUserId,
        int paymentId,
        CancellationToken cancellationToken = default
    )
    {
        var payment = await _payments.GetByIdAsync(paymentId, cancellationToken);
        if (payment is null || payment.EmployerUserId != employerUserId)
        {
            return null;
        }

        return ToResponse(payment);
    }

    public async Task<IReadOnlyList<PaymentSummary>> ListByShiftAsync(
        int employerUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        var shift = await _shifts.FindForEmployerAsync(shiftId, employerUserId, cancellationToken);
        if (shift is null)
        {
            return Array.Empty<PaymentSummary>();
        }

        var payments = await _payments.ListByShiftIdAsync(shiftId, cancellationToken);
        return payments.Select(ToSummary).ToList();
    }

    public async Task<PaymentOperationResult> CancelAsync(
        int employerUserId,
        int paymentId,
        CancellationToken cancellationToken = default
    )
    {
        var payment = await _payments.GetByIdAsync(paymentId, cancellationToken);
        if (payment is null || payment.EmployerUserId != employerUserId)
        {
            return PaymentOperationResult.Missing("Payment was not found.");
        }

        if (payment.Status == PaymentStatus.Cancelled)
        {
            return PaymentOperationResult.Ok(ToResponse(payment));
        }

        if (payment.Status != PaymentStatus.Pending)
        {
            return PaymentOperationResult.Fail(CancelNotAllowedMessage(payment.Status));
        }

        if (payment.PaidAt is not null)
        {
            return PaymentOperationResult.Fail(
                "This payment cannot be cancelled because PaidAt is set while status is still Pending."
            );
        }

        var attempts = await _attempts.ListByPaymentIdAsync(payment.Id, cancellationToken);
        var hasUnresolvedAttempt = attempts.Any(attempt =>
            attempt.Status
                is PaymentAttemptStatus.Created
                    or PaymentAttemptStatus.Pending
                    or PaymentAttemptStatus.TimedOut
        );
        if (hasUnresolvedAttempt)
        {
            return PaymentOperationResult.Conflicted(
                "This payment cannot be cancelled while a checkout attempt is still unresolved. Complete verification or wait for reconciliation.",
                ToResponse(payment)
            );
        }

        payment.Status = PaymentStatus.Cancelled;
        payment.UpdatedAt = DateTime.UtcNow;

        var save = await _payments.TrySaveChangesAsync(cancellationToken);
        switch (save.Outcome)
        {
            case PaymentSaveOutcome.Succeeded:
                break;

            case PaymentSaveOutcome.ConcurrencyConflict:
                _logger.LogWarning(
                    save.Exception,
                    "Concurrency conflict cancelling payment {PaymentId}",
                    paymentId
                );
                return PaymentOperationResult.Fail("Payment was modified by another request.");

            case PaymentSaveOutcome.UniqueConstraintViolation:
                _logger.LogError(
                    save.Exception,
                    "Unexpected unique constraint while cancelling payment {PaymentId}",
                    paymentId
                );
                throw save.Exception
                    ?? new InvalidOperationException("Payment could not be cancelled.");

            default:
                _logger.LogError(
                    save.Exception,
                    "Unexpected database error cancelling payment {PaymentId}",
                    paymentId
                );
                throw save.Exception
                    ?? new InvalidOperationException("Payment could not be cancelled.");
        }

        _logger.LogInformation("Cancelled payment {PaymentId}", paymentId);
        return PaymentOperationResult.Ok(ToResponse(payment));
    }

    private async Task<PaymentOperationResult> HandleExistingSlotPaymentAsync(
        Payment existing,
        decimal amount,
        string provider,
        CancellationToken cancellationToken
    )
    {
        if (existing.Status != PaymentStatus.Cancelled)
        {
            return PaymentOperationResult.Conflicted(
                ExistingActivePaymentMessage(existing.Status),
                ToResponse(existing)
            );
        }

        if (existing.PaidAt is not null)
        {
            return PaymentOperationResult.Fail(
                "This cancelled payment cannot be reactivated because funding already occurred."
            );
        }

        var attempts = await _attempts.ListByPaymentIdAsync(existing.Id, cancellationToken);
        if (attempts.Count > 0)
        {
            return PaymentOperationResult.Fail(
                "This cancelled payment cannot be reactivated because payment attempts already exist."
            );
        }

        // AsNoTracking load — attach via UpdateAsync; preserve Id and attempt history (none).
        existing.Amount = amount;
        existing.Currency = "INR";
        existing.Provider = provider;
        existing.Status = PaymentStatus.Pending;
        existing.StudentUserId = null;
        existing.ApplicationId = null;
        existing.PaidAt = null;
        existing.UpdatedAt = DateTime.UtcNow;

        await _payments.UpdateAsync(existing, cancellationToken);
        var save = await _payments.TrySaveChangesAsync(cancellationToken);
        switch (save.Outcome)
        {
            case PaymentSaveOutcome.Succeeded:
                break;

            case PaymentSaveOutcome.ConcurrencyConflict:
                _logger.LogWarning(
                    save.Exception,
                    "Concurrency conflict reactivating payment {PaymentId}",
                    existing.Id
                );
                return PaymentOperationResult.Fail("Payment was modified by another request.");

            case PaymentSaveOutcome.UniqueConstraintViolation:
                _logger.LogError(
                    save.Exception,
                    "Unexpected unique constraint while reactivating payment {PaymentId}",
                    existing.Id
                );
                throw save.Exception
                    ?? new InvalidOperationException("Payment could not be reactivated.");

            default:
                _logger.LogError(
                    save.Exception,
                    "Unexpected database error reactivating payment {PaymentId}",
                    existing.Id
                );
                throw save.Exception
                    ?? new InvalidOperationException("Payment could not be reactivated.");
        }

        _logger.LogInformation(
            "Reactivated payment {PaymentId} for shift {ShiftId} slot {SlotNumber}",
            existing.Id,
            existing.ShiftId,
            existing.SlotNumber
        );

        return PaymentOperationResult.Ok(ToResponse(existing));
    }

    private async Task<PaymentOperationResult> ConflictForExistingSlotAsync(
        int shiftId,
        int slotNumber,
        CancellationToken cancellationToken
    )
    {
        var raced = await _payments.GetByShiftAndSlotAsync(shiftId, slotNumber, cancellationToken);
        if (raced is not null)
        {
            return PaymentOperationResult.Conflicted(
                ExistingActivePaymentMessage(raced.Status),
                ToResponse(raced)
            );
        }

        return PaymentOperationResult.Conflicted(
            "A payment already exists for this slot."
        );
    }

    private static (string? Provider, string? Error) ResolveProvider(string? provider)
    {
        if (string.IsNullOrWhiteSpace(provider))
        {
            return (DefaultProvider, null);
        }

        var trimmed = provider.Trim();
        if (trimmed.Length == 0)
        {
            return (DefaultProvider, null);
        }

        if (trimmed.Length > ProviderMaxLength)
        {
            return (
                null,
                $"Provider must be at most {ProviderMaxLength} characters."
            );
        }

        return (trimmed, null);
    }

    private static string ExistingActivePaymentMessage(PaymentStatus status) =>
        status switch
        {
            PaymentStatus.Pending =>
                "A pending payment already exists for this slot.",
            PaymentStatus.AwaitingProviderConfirmation =>
                "A payment for this slot is awaiting provider confirmation.",
            PaymentStatus.Funded =>
                "A funded payment already exists for this slot.",
            PaymentStatus.Failed =>
                "A failed payment already exists for this slot and cannot be reactivated this way.",
            PaymentStatus.PartiallyRefunded =>
                "A partially refunded payment already exists for this slot.",
            PaymentStatus.Refunded =>
                "A refunded payment already exists for this slot.",
            PaymentStatus.Cancelled =>
                "A cancelled payment already exists for this slot.",
            _ => "A payment already exists for this slot.",
        };

    private static string CancelNotAllowedMessage(PaymentStatus status) =>
        status switch
        {
            PaymentStatus.Funded => "A funded payment cannot be cancelled.",
            PaymentStatus.AwaitingProviderConfirmation =>
                "A payment awaiting provider confirmation cannot be cancelled.",
            PaymentStatus.Failed =>
                "A failed payment cannot be cancelled; use the checkout retry flow instead.",
            PaymentStatus.PartiallyRefunded => "A partially refunded payment cannot be cancelled.",
            PaymentStatus.Refunded => "A refunded payment cannot be cancelled.",
            _ => "Only pending payments that have not been funded can be cancelled.",
        };

    public async Task<CheckoutOperationResult> StartCheckoutAsync(
        int employerUserId,
        int paymentId,
        string idempotencyKey,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return CheckoutOperationResult.Fail("Idempotency-Key header is required.");
        }

        idempotencyKey = idempotencyKey.Trim();
        if (idempotencyKey.Length > 100)
        {
            return CheckoutOperationResult.Fail("Idempotency-Key must be at most 100 characters.");
        }

        var payment = await _payments.GetByIdAsync(paymentId, cancellationToken);
        if (payment is null || payment.EmployerUserId != employerUserId)
        {
            return CheckoutOperationResult.Missing("Payment was not found.");
        }

        var shift = await _shifts.FindForEmployerAsync(
            payment.ShiftId,
            employerUserId,
            cancellationToken
        );
        if (shift is null)
        {
            return CheckoutOperationResult.Missing("Shift was not found.");
        }

        if (shift.Status != ShiftStatus.Draft)
        {
            return CheckoutOperationResult.Fail("Checkout is only available for draft shifts.");
        }

        if (payment.SlotNumber < 1 || payment.SlotNumber > shift.StudentsNeeded)
        {
            return CheckoutOperationResult.Fail(
                "This payment slot is outside the current shift capacity."
            );
        }

        if (payment.Status == PaymentStatus.Funded && payment.PaidAt is not null)
        {
            return CheckoutOperationResult.Conflicted("This payment is already funded.");
        }

        if (payment.Status != PaymentStatus.Pending && payment.Status != PaymentStatus.AwaitingProviderConfirmation)
        {
            return CheckoutOperationResult.Fail(
                $"Checkout is not available for payment status {payment.Status}."
            );
        }

        if (payment.PaidAt is not null)
        {
            return CheckoutOperationResult.Fail("This payment already has PaidAt set.");
        }

        if (
            !string.Equals(payment.Provider, DefaultProvider, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(payment.Provider, _provider.ProviderName, StringComparison.OrdinalIgnoreCase)
        )
        {
            return CheckoutOperationResult.Fail("Payment provider is not supported for checkout.");
        }

        var existingByKey = await _attempts.GetByIdempotencyKeyAsync(
            idempotencyKey,
            cancellationToken
        );
        if (existingByKey is not null)
        {
            if (existingByKey.PaymentId != payment.Id)
            {
                return CheckoutOperationResult.Conflicted(
                    "Idempotency-Key is already used for another payment."
                );
            }

            if (!string.IsNullOrWhiteSpace(existingByKey.ProviderOrderId))
            {
                return CheckoutOperationResult.Ok(
                    ToCheckoutSession(payment, existingByKey, _provider.PublicKeyId)
                );
            }

            return CheckoutOperationResult.Conflicted(
                "A checkout attempt with this Idempotency-Key exists but has no provider order yet. Do not retry until it is reconciled."
            );
        }

        var attempts = await _attempts.ListByPaymentIdAsync(payment.Id, cancellationToken);
        var unresolved = attempts
            .Where(attempt =>
                attempt.Status
                    is PaymentAttemptStatus.Created
                        or PaymentAttemptStatus.Pending
                        or PaymentAttemptStatus.TimedOut
            )
            .OrderByDescending(attempt => attempt.AttemptNumber)
            .FirstOrDefault();

        if (unresolved is not null)
        {
            // Different Idempotency-Key must not create another provider order while one is open.
            // Reuse the existing order when present; refuse only when the prior attempt is ambiguous.
            if (!string.IsNullOrWhiteSpace(unresolved.ProviderOrderId))
            {
                return CheckoutOperationResult.Ok(
                    ToCheckoutSession(payment, unresolved, _provider.PublicKeyId)
                );
            }

            return CheckoutOperationResult.Conflicted(
                "A previous checkout attempt is unresolved. Do not create another order until it is reconciled."
            );
        }

        var nextAttemptNumber =
            attempts.Count == 0 ? 1 : attempts.Max(attempt => attempt.AttemptNumber) + 1;
        var now = DateTime.UtcNow;
        var attempt = new PaymentAttempt
        {
            PaymentId = payment.Id,
            AttemptNumber = nextAttemptNumber,
            Provider = _provider.ProviderName,
            IdempotencyKey = idempotencyKey,
            Status = PaymentAttemptStatus.Created,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await _attempts.AddAsync(attempt, cancellationToken);
        var persistAttempt = await _payments.TrySaveChangesAsync(cancellationToken);
        if (persistAttempt.Outcome != PaymentSaveOutcome.Succeeded)
        {
            if (persistAttempt.Outcome == PaymentSaveOutcome.UniqueConstraintViolation)
            {
                var raced = await _attempts.GetByIdempotencyKeyAsync(
                    idempotencyKey,
                    cancellationToken
                );
                if (
                    raced is not null
                    && raced.PaymentId == payment.Id
                    && !string.IsNullOrWhiteSpace(raced.ProviderOrderId)
                )
                {
                    return CheckoutOperationResult.Ok(
                        ToCheckoutSession(payment, raced, _provider.PublicKeyId)
                    );
                }

                return CheckoutOperationResult.Conflicted(
                    "A checkout attempt with this Idempotency-Key already exists."
                );
            }

            if (persistAttempt.Outcome == PaymentSaveOutcome.ConcurrencyConflict)
            {
                return CheckoutOperationResult.Fail(
                    "Payment was modified by another request. Refresh and try again."
                );
            }

            throw persistAttempt.Exception
                ?? new InvalidOperationException("Checkout attempt could not be saved.");
        }

        var amountSubunits = decimal.ToInt64(decimal.Round(payment.Amount * 100m, 0, MidpointRounding.AwayFromZero));
        ProviderOrderCreateResult orderResult;
        try
        {
            orderResult = await _provider.CreateOrderAsync(
                new ProviderOrderCreateRequest
                {
                    AmountSubunits = amountSubunits,
                    Currency = payment.Currency,
                    Receipt = $"pay_{payment.Id}_a{attempt.AttemptNumber}",
                    Notes = new Dictionary<string, string>
                    {
                        ["earnmate_payment_id"] = payment.Id.ToString(),
                        ["earnmate_shift_id"] = payment.ShiftId.ToString(),
                        ["earnmate_slot_number"] = payment.SlotNumber.ToString(),
                        ["earnmate_attempt_id"] = attempt.Id.ToString(),
                    },
                },
                cancellationToken
            );
        }
        catch (InvalidOperationException ex)
        {
            attempt.Status = PaymentAttemptStatus.Failed;
            attempt.FailureCode = "provider_config";
            attempt.FailureReason = ex.Message;
            attempt.UpdatedAt = DateTime.UtcNow;
            await _attempts.UpdateAsync(attempt, cancellationToken);
            await _payments.TrySaveChangesAsync(cancellationToken);
            return CheckoutOperationResult.Fail(ex.Message);
        }

        if (!orderResult.Succeeded)
        {
            attempt.Status = orderResult.IsAmbiguousFailure
                ? PaymentAttemptStatus.TimedOut
                : PaymentAttemptStatus.Failed;
            attempt.FailureCode = orderResult.ErrorCode;
            attempt.FailureReason = orderResult.ErrorMessage;
            attempt.UpdatedAt = DateTime.UtcNow;
            await _attempts.UpdateAsync(attempt, cancellationToken);
            await _payments.TrySaveChangesAsync(cancellationToken);

            if (orderResult.IsAmbiguousFailure)
            {
                return CheckoutOperationResult.Conflicted(
                    orderResult.ErrorMessage
                        ?? "Checkout timed out ambiguously. Do not retry until reconciled."
                );
            }

            return CheckoutOperationResult.Fail(
                orderResult.ErrorMessage ?? "Provider order could not be created."
            );
        }

        attempt.ProviderOrderId = orderResult.ProviderOrderId;
        attempt.Status = PaymentAttemptStatus.Pending;
        attempt.UpdatedAt = DateTime.UtcNow;
        payment.Status = PaymentStatus.AwaitingProviderConfirmation;
        payment.UpdatedAt = DateTime.UtcNow;
        payment.Provider = _provider.ProviderName;

        await _attempts.UpdateAsync(attempt, cancellationToken);
        var saveOrder = await _payments.TrySaveChangesAsync(cancellationToken);
        if (saveOrder.Outcome != PaymentSaveOutcome.Succeeded)
        {
            _logger.LogError(
                saveOrder.Exception,
                "Provider order {OrderId} created but EarnMate failed to persist checkout state for payment {PaymentId}",
                orderResult.ProviderOrderId,
                payment.Id
            );
            throw saveOrder.Exception
                ?? new InvalidOperationException(
                    "Provider order was created but could not be saved. Reconcile before retrying."
                );
        }

        _logger.LogInformation(
            "Checkout started for payment {PaymentId} attempt {AttemptId} order {OrderId}",
            payment.Id,
            attempt.Id,
            attempt.ProviderOrderId
        );

        return CheckoutOperationResult.Ok(
            ToCheckoutSession(payment, attempt, _provider.PublicKeyId)
        );
    }

    public async Task<PaymentOperationResult> VerifyPaymentAsync(
        int employerUserId,
        int paymentId,
        VerifyPaymentRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var payment = await _payments.GetByIdAsync(paymentId, cancellationToken);
        if (payment is null || payment.EmployerUserId != employerUserId)
        {
            return PaymentOperationResult.Missing("Payment was not found.");
        }

        // Preserve prior browser behavior: Funded short-circuit before checkout signature.
        if (payment.Status == PaymentStatus.Funded)
        {
            var fundedAttempts = await _attempts.ListByPaymentIdAsync(
                payment.Id,
                cancellationToken
            );
            var matching = fundedAttempts.FirstOrDefault(row =>
                string.Equals(
                    row.ProviderPaymentId,
                    request.RazorpayPaymentId,
                    StringComparison.Ordinal
                )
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

        if (payment.Status != PaymentStatus.AwaitingProviderConfirmation)
        {
            return PaymentOperationResult.Fail(
                $"Verification is only available when payment status is AwaitingProviderConfirmation (current: {payment.Status})."
            );
        }

        var attempt = await _attempts.GetTrackedByPaymentIdAndProviderOrderIdAsync(
            payment.Id,
            request.RazorpayOrderId,
            cancellationToken
        );

        if (attempt is null)
        {
            return PaymentOperationResult.Fail(
                "No payment attempt matches the provided Razorpay order id."
            );
        }

        bool signatureValid;
        try
        {
            signatureValid = _provider.VerifyCheckoutSignature(
                request.RazorpayOrderId,
                request.RazorpayPaymentId,
                request.RazorpaySignature,
                attempt.Id
            );
        }
        catch (InvalidOperationException ex)
        {
            return PaymentOperationResult.Fail(ex.Message);
        }

        if (!signatureValid)
        {
            return PaymentOperationResult.Fail("Razorpay payment signature is invalid.");
        }

        return await _confirmation.ConfirmCapturedPaymentAsync(
            new ConfirmCapturedPaymentCommand
            {
                PaymentId = payment.Id,
                PaymentAttemptId = attempt.Id,
                ProviderPaymentId = request.RazorpayPaymentId,
                ProviderOrderId = request.RazorpayOrderId,
            },
            cancellationToken
        );
    }

    private CheckoutSessionResponse ToCheckoutSession(
        Payment payment,
        PaymentAttempt attempt,
        string publicKeyId
    ) =>
        new()
        {
            PaymentId = payment.Id,
            PaymentAttemptId = attempt.Id,
            ProviderOrderId = attempt.ProviderOrderId ?? string.Empty,
            RazorpayKeyId = publicKeyId,
            Amount = payment.Amount,
            Currency = payment.Currency,
            Status = payment.Status.ToString(),
        };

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

    private static PaymentSummary ToSummary(Payment payment) =>
        new()
        {
            Id = payment.Id,
            ShiftId = payment.ShiftId,
            SlotNumber = payment.SlotNumber,
            Amount = payment.Amount,
            Currency = payment.Currency,
            Provider = payment.Provider,
            Status = payment.Status,
            StudentUserId = payment.StudentUserId,
            ApplicationId = payment.ApplicationId,
            CreatedAt = payment.CreatedAt,
            UpdatedAt = payment.UpdatedAt,
            PaidAt = payment.PaidAt,
        };
}
