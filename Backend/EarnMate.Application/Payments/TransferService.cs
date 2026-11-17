using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Options;
using EarnMate.Domain.Entities.Payment;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EarnMate.Application.Payments;

public sealed class TransferService : ITransferService
{
    public const int IdempotencyKeyMinLength = 8;
    public const int IdempotencyKeyMaxLength = 100;
    private const byte ApplicationStatusHired = 4;

    private readonly IPaymentRepository _payments;
    private readonly IPaymentAttemptRepository _attempts;
    private readonly IRefundRepository _refunds;
    private readonly ITransferRepository _transfers;
    private readonly IStudentPaymentAccountRepository _accounts;
    private readonly IPayoutFactsReader _facts;
    private readonly IPaymentProvider _provider;
    private readonly IAppDbTransaction _transactions;
    private readonly TransfersOptions _options;
    private readonly ILogger<TransferService> _logger;

    public TransferService(
        IPaymentRepository payments,
        IPaymentAttemptRepository attempts,
        IRefundRepository refunds,
        ITransferRepository transfers,
        IStudentPaymentAccountRepository accounts,
        IPayoutFactsReader facts,
        IPaymentProvider provider,
        IAppDbTransaction transactions,
        IOptions<TransfersOptions> options,
        ILogger<TransferService> logger
    )
    {
        _payments = payments;
        _attempts = attempts;
        _refunds = refunds;
        _transfers = transfers;
        _accounts = accounts;
        _facts = facts;
        _provider = provider;
        _transactions = transactions;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<PayoutEligibilityResponse> CheckEligibilityAsync(
        int paymentId,
        int? actingStudentUserId,
        int? actingEmployerUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default
    )
    {
        var payment = await _payments.GetByIdAsync(paymentId, cancellationToken);
        if (payment is null || !CanViewPayment(payment, actingStudentUserId, actingEmployerUserId, isAdmin))
        {
            return new PayoutEligibilityResponse
            {
                PaymentId = paymentId,
                IsEligible = false,
                TransfersFeatureEnabled = _options.Enabled,
                BlockingReasons = new[] { "Payment was not found." },
            };
        }

        var refunds = await _refunds.ListByPaymentIdAsync(paymentId, cancellationToken);
        var transfers = await _transfers.ListByPaymentIdAsync(paymentId, cancellationToken);
        var reasons = await CollectBlockingReasonsAsync(payment, refunds, transfers, cancellationToken);
        var remaining = PaymentFundsRules.RemainingAvailable(payment.Amount, refunds, transfers);

        return new PayoutEligibilityResponse
        {
            PaymentId = payment.Id,
            IsEligible = reasons.Count == 0 && remaining > 0m,
            TransfersFeatureEnabled = _options.Enabled,
            PaymentAmount = payment.Amount,
            RemainingPayoutAmount = remaining,
            Currency = payment.Currency,
            PaymentStatus = payment.Status.ToString(),
            BlockingReasons = reasons,
        };
    }

    public async Task<TransferOperationResult> CreateAsync(
        int paymentId,
        string idempotencyKey,
        bool isAdmin,
        CancellationToken cancellationToken = default
    )
    {
        if (!isAdmin)
        {
            return TransferOperationResult.Fail(
                "Transfer creation requires an authorized administrative workflow."
            );
        }

        return await CreateInternalAsync(
            paymentId,
            idempotencyKey,
            requiredEmployerUserId: null,
            cancellationToken
        );
    }

    public async Task<TransferOperationResult> CreateForEmployerAsync(
        int employerUserId,
        int paymentId,
        string idempotencyKey,
        CancellationToken cancellationToken = default
    )
    {
        if (employerUserId <= 0)
        {
            return TransferOperationResult.Fail("Employer authorization is required.");
        }

        var payment = await _payments.GetByIdAsync(paymentId, cancellationToken);
        if (payment is null || payment.EmployerUserId != employerUserId)
        {
            return TransferOperationResult.Missing(
                "Payment was not found for this employer."
            );
        }

        return await CreateInternalAsync(
            paymentId,
            idempotencyKey,
            requiredEmployerUserId: employerUserId,
            cancellationToken
        );
    }

    private async Task<TransferOperationResult> CreateInternalAsync(
        int paymentId,
        string idempotencyKey,
        int? requiredEmployerUserId,
        CancellationToken cancellationToken
    )
    {
        if (!_options.Enabled)
        {
            return TransferOperationResult.Disabled(
                "Student transfers are disabled (Transfers:Enabled=false). No provider transfer was attempted."
            );
        }

        var keyError = ValidateIdempotencyKey(idempotencyKey);
        if (keyError is not null)
        {
            return TransferOperationResult.Fail(keyError);
        }

        var key = idempotencyKey.Trim();
        var existing = await _transfers.GetByIdempotencyKeyAsync(key, cancellationToken);
        if (existing is not null)
        {
            if (existing.PaymentId != paymentId)
            {
                return TransferOperationResult.Conflicted(
                    "Idempotency key was already used for a different payment transfer."
                );
            }

            return TransferOperationResult.Ok(ToResponse(existing));
        }

        if (requiredEmployerUserId is not null)
        {
            var owned = await _payments.GetByIdAsync(paymentId, cancellationToken);
            if (owned is null || owned.EmployerUserId != requiredEmployerUserId.Value)
            {
                return TransferOperationResult.Missing(
                    "Payment was not found for this employer."
                );
            }
        }

        Transfer? reserved;
        try
        {
            reserved = await _transactions.ExecuteSerializableAsync(
                ct => ReserveTransferAsync(paymentId, key, retryAfterFailed: false, ct),
                cancellationToken
            );
        }
        catch (TransferReservationException ex)
        {
            return MapReservationFailure(ex);
        }

        if (reserved is null)
        {
            return TransferOperationResult.Fail("Transfer could not be reserved.");
        }

        return await ExecuteProviderCreateAsync(reserved, cancellationToken);
    }

    public async Task<TransferResponse?> GetForStudentAsync(
        int studentUserId,
        int transferId,
        CancellationToken cancellationToken = default
    )
    {
        var transfer = await _transfers.GetByIdAsync(transferId, cancellationToken);
        if (transfer is null)
        {
            return null;
        }

        var account = await _accounts.GetByIdAsync(transfer.StudentPaymentAccountId, cancellationToken);
        if (account is null || account.StudentUserId != studentUserId)
        {
            return null;
        }

        return ToResponse(transfer);
    }

    public async Task<IReadOnlyList<TransferResponse>> ListForStudentAsync(
        int studentUserId,
        CancellationToken cancellationToken = default
    )
    {
        var transfers = await _transfers.ListByStudentUserIdAsync(studentUserId, cancellationToken);
        return transfers.Select(ToResponse).ToList();
    }

    public async Task<TransferOperationResult> SyncAsync(
        int transferId,
        bool isAdmin,
        CancellationToken cancellationToken = default
    )
    {
        if (!isAdmin)
        {
            return TransferOperationResult.Fail("Transfer sync requires administrative authorization.");
        }

        if (!_options.Enabled)
        {
            return TransferOperationResult.Disabled(
                "Student transfers are disabled; provider sync is not available."
            );
        }

        var transfer = await _transfers.GetByIdAsync(transferId, cancellationToken);
        if (transfer is null)
        {
            return TransferOperationResult.Missing("Transfer was not found.");
        }

        if (string.IsNullOrWhiteSpace(transfer.ProviderTransferId))
        {
            return TransferOperationResult.Conflicted(
                "Transfer has no provider transfer id. Reconcile carefully; do not create a duplicate."
            );
        }

        var details = await _provider.FetchTransferAsync(
            transfer.ProviderTransferId,
            cancellationToken
        );
        if (details is null)
        {
            return TransferOperationResult.Fail("Provider transfer status could not be fetched.");
        }

        await ApplyProviderStatusAsync(
            transfer.Id,
            TransferStatusRules.MapProviderTransferStatus(details.TransferStatus),
            TransferStatusRules.MapProviderSettlementStatus(details.SettlementStatus),
            cancellationToken
        );

        var refreshed = await _transfers.GetByIdAsync(transferId, cancellationToken);
        return refreshed is null
            ? TransferOperationResult.Missing("Transfer was not found.")
            : TransferOperationResult.Ok(ToResponse(refreshed));
    }

    public async Task<TransferOperationResult> RetryFailedAsync(
        int paymentId,
        string idempotencyKey,
        bool isAdmin,
        CancellationToken cancellationToken = default
    )
    {
        if (!isAdmin)
        {
            return TransferOperationResult.Fail(
                "Transfer retry requires an authorized administrative workflow."
            );
        }

        if (!_options.Enabled)
        {
            return TransferOperationResult.Disabled(
                "Student transfers are disabled (Transfers:Enabled=false)."
            );
        }

        var keyError = ValidateIdempotencyKey(idempotencyKey);
        if (keyError is not null)
        {
            return TransferOperationResult.Fail(keyError);
        }

        var existingAttempts = await _transfers.ListByPaymentIdAsync(paymentId, cancellationToken);
        var latest = existingAttempts.OrderByDescending(t => t.AttemptNumber).FirstOrDefault();
        if (latest is null)
        {
            return TransferOperationResult.Fail("No prior transfer attempt exists to retry.");
        }

        if (PaymentFundsRules.TransferReserves(latest.TransferStatus))
        {
            return TransferOperationResult.Conflicted(
                "Previous transfer attempt is still reserved or uncertain. Reconcile before retrying.",
                ToResponse(latest)
            );
        }

        if (!TransferStatusRules.IsConfirmedFailure(latest.TransferStatus))
        {
            return TransferOperationResult.Conflicted(
                "Retry is only allowed after a confirmed failed transfer attempt.",
                ToResponse(latest)
            );
        }

        var key = idempotencyKey.Trim();
        var byKey = await _transfers.GetByIdempotencyKeyAsync(key, cancellationToken);
        if (byKey is not null)
        {
            return byKey.PaymentId == paymentId
                ? TransferOperationResult.Ok(ToResponse(byKey))
                : TransferOperationResult.Conflicted(
                    "Idempotency key was already used for a different payment transfer."
                );
        }

        Transfer? reserved;
        try
        {
            reserved = await _transactions.ExecuteSerializableAsync(
                ct => ReserveTransferAsync(paymentId, key, retryAfterFailed: true, ct),
                cancellationToken
            );
        }
        catch (TransferReservationException ex)
        {
            return MapReservationFailure(ex);
        }

        if (reserved is null)
        {
            return TransferOperationResult.Fail("Transfer retry could not be reserved.");
        }

        return await ExecuteProviderCreateAsync(reserved, cancellationToken);
    }

    public async Task<WebhookEventHandleResult> ApplyProviderTransferEventAsync(
        string? providerTransferId,
        string eventType,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(providerTransferId))
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.MissingIdentifiers,
                eventType,
                reason: "Transfer event requires transfer_id."
            );
        }

        var transfer = await _transfers.GetByProviderTransferIdAsync(
            _provider.ProviderName,
            providerTransferId.Trim(),
            cancellationToken
        );
        if (transfer is null)
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.TransferNotFound,
                eventType,
                reason: "No local transfer matches provider transfer id."
            );
        }

        TransferStatus mappedTransfer;
        SettlementStatus mappedSettlement;
        switch (eventType)
        {
            case "transfer.processed":
                mappedTransfer = TransferStatus.Succeeded;
                mappedSettlement = SettlementStatus.Pending;
                break;
            case "transfer.failed":
                mappedTransfer = TransferStatus.Failed;
                mappedSettlement = SettlementStatus.Failed;
                break;
            case "settlement.processed":
                mappedTransfer = transfer.TransferStatus;
                mappedSettlement = SettlementStatus.Settled;
                break;
            default:
                mappedTransfer = TransferStatus.Processing;
                mappedSettlement = SettlementStatus.Pending;
                break;
        }

        if (
            !TransferStatusRules.CanTransitionTransfer(transfer.TransferStatus, mappedTransfer)
            && !TransferStatusRules.CanTransitionSettlement(
                transfer.SettlementStatus,
                mappedSettlement
            )
        )
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.IgnoredNonFunding,
                eventType,
                reason: $"Transfer {transfer.Id} already terminal; ignoring {eventType}."
            );
        }

        var applied = await ApplyProviderStatusAsync(
            transfer.Id,
            mappedTransfer,
            mappedSettlement,
            cancellationToken
        );
        if (!applied)
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.ConfirmationConflict,
                eventType,
                reason: "Transfer status update conflicted."
            );
        }

        return WebhookEventHandleResult.Create(
            WebhookEventHandleOutcome.TransferApplied,
            eventType,
            reason: $"Transfer {transfer.Id} updated from {eventType}."
        );
    }

    private async Task<TransferOperationResult> ExecuteProviderCreateAsync(
        Transfer reserved,
        CancellationToken cancellationToken
    )
    {
        var providerPaymentId = await ResolveProviderPaymentIdAsync(
            reserved.PaymentId,
            cancellationToken
        );
        var account = await _accounts.GetByIdAsync(
            reserved.StudentPaymentAccountId,
            cancellationToken
        );
        if (
            string.IsNullOrWhiteSpace(providerPaymentId)
            || account is null
            || string.IsNullOrWhiteSpace(account.ProviderAccountId)
        )
        {
            await ApplyProviderStatusAsync(
                reserved.Id,
                TransferStatus.Failed,
                SettlementStatus.Failed,
                cancellationToken,
                failureCode: "missing_provider_refs",
                failureReason: "Missing provider payment or account reference."
            );
            return TransferOperationResult.Fail("Missing provider payment or account reference.");
        }

        ProviderTransferCreateResult providerResult;
        try
        {
            providerResult = await _provider.CreateTransferAsync(
                new ProviderTransferCreateRequest
                {
                    ProviderPaymentId = providerPaymentId,
                    ProviderAccountId = account.ProviderAccountId,
                    AmountSubunits = ProviderMoneyUnits.ToSubunits(reserved.Amount),
                    Currency = reserved.Currency,
                    IdempotencyKey = reserved.IdempotencyKey,
                },
                cancellationToken
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected provider error creating transfer {TransferId}", reserved.Id);
            return TransferOperationResult.Conflicted(
                "Transfer provider call failed ambiguously. Reconcile before retrying.",
                ToResponse(reserved)
            );
        }

        if (providerResult.IsAmbiguousFailure)
        {
            return TransferOperationResult.Conflicted(
                "Transfer provider call timed out or failed ambiguously. Do not retry until reconciled.",
                ToResponse(reserved)
            );
        }

        if (!providerResult.Succeeded || string.IsNullOrWhiteSpace(providerResult.ProviderTransferId))
        {
            await ApplyProviderStatusAsync(
                reserved.Id,
                TransferStatus.Failed,
                SettlementStatus.Failed,
                cancellationToken,
                providerTransferId: null,
                failureCode: providerResult.ErrorCode,
                failureReason: providerResult.ErrorMessage ?? "Provider rejected the transfer."
            );
            return TransferOperationResult.Fail(
                providerResult.ErrorMessage ?? "Provider rejected the transfer."
            );
        }

        await ApplyProviderStatusAsync(
            reserved.Id,
            TransferStatusRules.MapProviderTransferStatus(providerResult.ProviderTransferStatus),
            TransferStatusRules.MapProviderSettlementStatus(providerResult.ProviderSettlementStatus),
            cancellationToken,
            providerResult.ProviderTransferId
        );

        var refreshed = await _transfers.GetByIdAsync(reserved.Id, cancellationToken);
        return refreshed is null
            ? TransferOperationResult.Fail("Transfer was accepted but could not be reloaded.")
            : TransferOperationResult.Ok(ToResponse(refreshed));
    }

    private async Task<Transfer?> ReserveTransferAsync(
        int paymentId,
        string idempotencyKey,
        bool retryAfterFailed,
        CancellationToken cancellationToken
    )
    {
        var raced = await _transfers.GetTrackedByIdempotencyKeyAsync(
            idempotencyKey,
            cancellationToken
        );
        if (raced is not null)
        {
            if (raced.PaymentId != paymentId)
            {
                throw new TransferReservationException(
                    TransferReservationFailure.Conflict,
                    "Idempotency key was already used for a different payment transfer."
                );
            }

            return raced;
        }

        var payment = await _payments.GetByIdForUpdateAsync(paymentId, cancellationToken);
        if (payment is null)
        {
            throw new TransferReservationException(
                TransferReservationFailure.NotFound,
                "Payment was not found."
            );
        }

        var refunds = await _refunds.ListByPaymentIdForUpdateAsync(paymentId, cancellationToken);
        var transfers = await _transfers.ListByPaymentIdForUpdateAsync(
            paymentId,
            cancellationToken
        );
        var reasons = await CollectBlockingReasonsAsync(payment, refunds, transfers, cancellationToken);
        if (reasons.Count > 0)
        {
            throw new TransferReservationException(
                TransferReservationFailure.Invalid,
                string.Join(" ", reasons)
            );
        }

        if (
            !retryAfterFailed
            && transfers.Any(t => PaymentFundsRules.TransferReserves(t.TransferStatus))
        )
        {
            throw new TransferReservationException(
                TransferReservationFailure.Conflict,
                "A pending or uncertain transfer already reserves funds for this payment."
            );
        }

        var remaining = PaymentFundsRules.RemainingAvailable(payment.Amount, refunds, transfers);
        if (remaining <= 0m)
        {
            throw new TransferReservationException(
                TransferReservationFailure.Conflict,
                "No remaining payout-eligible amount after refunds and transfers."
            );
        }

        var account = await _accounts.GetCurrentByStudentAndProviderAsync(
            payment.StudentUserId!.Value,
            _provider.ProviderName,
            cancellationToken
        );
        if (
            account is null
            || !account.IsCurrent
            || account.AccountStatus != StudentPaymentAccountStatus.Active
        )
        {
            throw new TransferReservationException(
                TransferReservationFailure.Invalid,
                "Student payout account is missing or not Active."
            );
        }

        var attemptNumber = (await _transfers.GetMaxAttemptNumberAsync(paymentId, cancellationToken)) + 1;
        var now = DateTime.UtcNow;
        var transfer = new Transfer
        {
            PaymentId = paymentId,
            StudentPaymentAccountId = account.Id,
            Provider = _provider.ProviderName,
            IdempotencyKey = idempotencyKey,
            AttemptNumber = attemptNumber,
            Amount = remaining,
            Currency = payment.Currency,
            TransferStatus = TransferStatus.Created,
            SettlementStatus = SettlementStatus.NotStarted,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await _transfers.AddAsync(transfer, cancellationToken);
        var save = await _payments.TrySaveChangesAsync(cancellationToken);
        return save.Outcome switch
        {
            PaymentSaveOutcome.Succeeded => transfer,
            PaymentSaveOutcome.UniqueConstraintViolation =>
                await _transfers.GetByIdempotencyKeyAsync(idempotencyKey, cancellationToken)
                    is { } again
                && again.PaymentId == paymentId
                    ? again
                    : throw new TransferReservationException(
                        TransferReservationFailure.Conflict,
                        "Idempotency key was already used for a different transfer."
                    ),
            PaymentSaveOutcome.ConcurrencyConflict => throw new TransferReservationException(
                TransferReservationFailure.Conflict,
                "Payment was modified concurrently. Refresh and try again."
            ),
            _ => throw new TransferReservationException(
                TransferReservationFailure.Invalid,
                save.Exception?.Message ?? "Transfer reservation could not be saved."
            ),
        };
    }

    private async Task<bool> ApplyProviderStatusAsync(
        int transferId,
        TransferStatus nextTransfer,
        SettlementStatus nextSettlement,
        CancellationToken cancellationToken,
        string? providerTransferId = null,
        string? failureCode = null,
        string? failureReason = null
    )
    {
        return await _transactions.ExecuteSerializableAsync(
            async ct =>
            {
                var transfer = await _transfers.GetTrackedByIdAsync(transferId, ct);
                if (transfer is null)
                {
                    return false;
                }

                var transferChanged = TransferStatusRules.CanTransitionTransfer(
                    transfer.TransferStatus,
                    nextTransfer
                );
                var settlementChanged = TransferStatusRules.CanTransitionSettlement(
                    transfer.SettlementStatus,
                    nextSettlement
                );
                if (!transferChanged && !settlementChanged)
                {
                    return true;
                }

                var now = DateTime.UtcNow;
                if (
                    transferChanged
                    && TransferStatusRules.CanTransitionTransfer(
                        transfer.TransferStatus,
                        nextTransfer
                    )
                )
                {
                    transfer.TransferStatus = nextTransfer;
                    if (
                        nextTransfer
                        is TransferStatus.Initiated
                            or TransferStatus.Processing
                            or TransferStatus.Succeeded
                    )
                    {
                        transfer.InitiatedAt ??= now;
                    }
                }

                if (
                    settlementChanged
                    && TransferStatusRules.CanTransitionSettlement(
                        transfer.SettlementStatus,
                        nextSettlement
                    )
                )
                {
                    transfer.SettlementStatus = nextSettlement;
                    if (nextSettlement == SettlementStatus.Settled)
                    {
                        transfer.SettledAt ??= now;
                    }
                }

                if (
                    !string.IsNullOrWhiteSpace(providerTransferId)
                    && string.IsNullOrWhiteSpace(transfer.ProviderTransferId)
                )
                {
                    transfer.ProviderTransferId = providerTransferId.Trim();
                }

                if (!string.IsNullOrWhiteSpace(failureCode))
                {
                    transfer.FailureCode = failureCode;
                }

                if (!string.IsNullOrWhiteSpace(failureReason))
                {
                    transfer.FailureReason = failureReason;
                }

                transfer.UpdatedAt = now;
                await _transfers.UpdateAsync(transfer, ct);
                var save = await _payments.TrySaveChangesAsync(ct);
                return save.Outcome == PaymentSaveOutcome.Succeeded;
            },
            cancellationToken
        );
    }

    private async Task<List<string>> CollectBlockingReasonsAsync(
        Payment payment,
        IReadOnlyList<Refund> refunds,
        IReadOnlyList<Transfer> transfers,
        CancellationToken cancellationToken
    )
    {
        var reasons = new List<string>();

        if (payment.Status is not (PaymentStatus.Funded or PaymentStatus.PartiallyRefunded))
        {
            reasons.Add($"Payment status {payment.Status} is not payout-eligible.");
        }

        if (payment.PaidAt is null)
        {
            reasons.Add("Payment has no PaidAt confirmation.");
        }

        if (payment.StudentUserId is null)
        {
            reasons.Add("Payment is not allocated to a student.");
        }

        if (payment.ApplicationId is null)
        {
            reasons.Add("Payment has no ApplicationId allocation.");
        }

        if (!string.Equals(payment.Provider, _provider.ProviderName, StringComparison.Ordinal))
        {
            reasons.Add("Payment provider is not supported for transfers.");
        }

        var providerPaymentId = await ResolveProviderPaymentIdAsync(payment.Id, cancellationToken);
        if (string.IsNullOrWhiteSpace(providerPaymentId))
        {
            reasons.Add("Payment has no confirmed provider payment reference.");
        }

        if (payment.StudentUserId is not null)
        {
            var account = await _accounts.GetCurrentByStudentAndProviderAsync(
                payment.StudentUserId.Value,
                _provider.ProviderName,
                cancellationToken
            );
            if (account is null)
            {
                reasons.Add("Student has no current payout account.");
            }
            else if (
                account.AccountStatus != StudentPaymentAccountStatus.Active
                || !account.IsCurrent
            )
            {
                reasons.Add("Student payout account is not Active.");
            }
        }

        if (payment.ApplicationId is not null)
        {
            var app = await _facts.GetApplicationFactsAsync(
                payment.ApplicationId.Value,
                cancellationToken
            );
            if (app is null)
            {
                reasons.Add("Related application was not found.");
            }
            else
            {
                if (!app.ShiftExists || app.ShiftId != payment.ShiftId)
                {
                    reasons.Add("Related shift is missing or does not match the payment.");
                }

                if (payment.StudentUserId is not null && app.StudentUserId != payment.StudentUserId)
                {
                    reasons.Add("Application student does not match payment allocation.");
                }

                if (app.Status != ApplicationStatusHired || app.HiredAt is null)
                {
                    reasons.Add("Application is not hired.");
                }
            }

            var attendance = await _facts.GetAttendanceByApplicationAsync(
                payment.ApplicationId.Value,
                cancellationToken
            );
            if (attendance is null)
            {
                reasons.Add(
                    "Work-completion evidence is missing (no attendance check-in/out record)."
                );
            }
            else if (!attendance.WorkCompleted)
            {
                reasons.Add(
                    "Work is not completed (employer QR check-in and check-out are both required)."
                );
            }
        }

        var remaining = PaymentFundsRules.RemainingAvailable(payment.Amount, refunds, transfers);
        if (remaining <= 0m)
        {
            reasons.Add("No remaining payout-eligible amount after refunds and transfers.");
        }

        return reasons;
    }

    private async Task<string?> ResolveProviderPaymentIdAsync(
        int paymentId,
        CancellationToken cancellationToken
    )
    {
        var attempts =
            await _attempts.ListByPaymentIdAsync(paymentId, cancellationToken)
            ?? Array.Empty<PaymentAttempt>();
        return attempts
            .Where(attempt =>
                attempt.Status == PaymentAttemptStatus.Succeeded
                && !string.IsNullOrWhiteSpace(attempt.ProviderPaymentId)
            )
            .OrderByDescending(attempt => attempt.UpdatedAt)
            .Select(attempt => attempt.ProviderPaymentId)
            .FirstOrDefault();
    }

    private static bool CanViewPayment(
        Payment payment,
        int? studentUserId,
        int? employerUserId,
        bool isAdmin
    )
    {
        if (isAdmin)
        {
            return true;
        }

        if (employerUserId is not null && payment.EmployerUserId == employerUserId)
        {
            return true;
        }

        if (studentUserId is not null && payment.StudentUserId == studentUserId)
        {
            return true;
        }

        return false;
    }

    private static TransferResponse ToResponse(Transfer transfer) =>
        new()
        {
            TransferId = transfer.Id,
            PaymentId = transfer.PaymentId,
            AttemptNumber = transfer.AttemptNumber,
            Amount = transfer.Amount,
            Currency = transfer.Currency,
            TransferStatus = transfer.TransferStatus.ToString(),
            SettlementStatus = transfer.SettlementStatus.ToString(),
            ProviderTransferId = transfer.ProviderTransferId,
            FailureCode = transfer.FailureCode,
            FailureReason = transfer.FailureReason,
            CreatedAt = transfer.CreatedAt,
            UpdatedAt = transfer.UpdatedAt,
            InitiatedAt = transfer.InitiatedAt,
            SettledAt = transfer.SettledAt,
        };

    private static string? ValidateIdempotencyKey(string? idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return "Idempotency-Key header is required.";
        }

        var key = idempotencyKey.Trim();
        if (key.Length < IdempotencyKeyMinLength || key.Length > IdempotencyKeyMaxLength)
        {
            return $"Idempotency-Key must be between {IdempotencyKeyMinLength} and {IdempotencyKeyMaxLength} characters.";
        }

        return null;
    }

    private static TransferOperationResult MapReservationFailure(TransferReservationException ex) =>
        ex.Failure switch
        {
            TransferReservationFailure.NotFound => TransferOperationResult.Missing(ex.Message),
            TransferReservationFailure.Conflict => TransferOperationResult.Conflicted(ex.Message),
            _ => TransferOperationResult.Fail(ex.Message),
        };

    private enum TransferReservationFailure
    {
        Invalid = 1,
        NotFound = 2,
        Conflict = 3,
    }

    private sealed class TransferReservationException : Exception
    {
        public TransferReservationException(TransferReservationFailure failure, string message)
            : base(message)
        {
            Failure = failure;
        }

        public TransferReservationFailure Failure { get; }
    }
}
