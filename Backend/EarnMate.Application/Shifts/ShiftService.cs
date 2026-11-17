using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Notifications;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Domain.Entities.Shift;
using Microsoft.Extensions.Logging;

namespace EarnMate.Application.Shifts;

public class ShiftService : IShiftService
{
    private readonly IShiftRepository _shifts;
    private readonly IPaymentRepository _payments;
    private readonly IPaymentAttemptRepository _paymentAttempts;
    private readonly IAppDbTransaction _transactions;
    private readonly INotificationDeliveryService _notifications;
    private readonly ILogger<ShiftService> _logger;

    public ShiftService(
        IShiftRepository shifts,
        IPaymentRepository payments,
        IPaymentAttemptRepository paymentAttempts,
        IAppDbTransaction transactions,
        INotificationDeliveryService notifications,
        ILogger<ShiftService> logger
    )
    {
        _shifts = shifts;
        _payments = payments;
        _paymentAttempts = paymentAttempts;
        _transactions = transactions;
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<SaveShiftResult> SaveDraftAsync(
        int employerUserId,
        SaveShiftRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (!await _shifts.EmployerExistsAsync(employerUserId, cancellationToken))
        {
            return SaveShiftResult.Fail("Employer profile was not found.");
        }

        var lookupError = await ValidateLookupsAsync(request, cancellationToken);
        if (lookupError is not null)
        {
            return SaveShiftResult.Fail(lookupError);
        }

        var shift = new Shift
        {
            EmployerUserId = employerUserId,
            ShiftRoleId = request.ShiftRoleId is > 0 ? request.ShiftRoleId : null,
            CustomRoleName = string.IsNullOrWhiteSpace(request.CustomRoleName)
                ? null
                : request.CustomRoleName.Trim(),
            StudentsNeeded = request.StudentsNeeded,
            FloorStation = request.FloorStation.Trim(),
            StartsAt = request.StartsAt,
            EndsAt = request.EndsAt,
            IsUrgent = request.IsUrgent,
            HourlyRateId = request.HourlyRateId,
            RadiusKm = request.RadiusKm,
            Status = ShiftStatus.Draft,
            CreatedAt = DateTime.UtcNow,
            Skills = request
                .SkillIds.Distinct()
                .Select(id => new ShiftSkill { SkillId = id })
                .ToList(),
        };

        await _shifts.AddAsync(shift, cancellationToken);
        await _shifts.SaveChangesAsync(cancellationToken);

        var saved = await _shifts.GetForEmployerAsync(shift.Id, employerUserId, cancellationToken);
        return saved is null
            ? SaveShiftResult.Fail("Shift could not be saved.")
            : SaveShiftResult.Ok(saved);
    }

    public Task<IReadOnlyList<EmployerShiftSummary>> ListAsync(
        int employerUserId,
        CancellationToken cancellationToken = default
    )
    {
        return _shifts.ListForEmployerAsync(employerUserId, cancellationToken);
    }

    public Task<ShiftResponse?> GetAsync(
        int employerUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        return _shifts.GetForEmployerAsync(shiftId, employerUserId, cancellationToken);
    }

    public Task<SaveShiftResult> PublishAsync(
        int employerUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        // Serializable transaction + UPDLOCK on Shift and Payment rows: funding check and
        // status update commit together; concurrent payment changes cannot invalidate the gate.
        return _transactions.ExecuteSerializableAsync(
            ct => PublishInsideTransactionAsync(employerUserId, shiftId, ct),
            cancellationToken
        );
    }

    private async Task<SaveShiftResult> PublishInsideTransactionAsync(
        int employerUserId,
        int shiftId,
        CancellationToken cancellationToken
    )
    {
        var shift = await _shifts.FindForEmployerForUpdateAsync(
            shiftId,
            employerUserId,
            cancellationToken
        );
        if (shift is null)
        {
            return SaveShiftResult.Missing("Shift was not found.");
        }

        if (shift.Status != ShiftStatus.Draft)
        {
            return SaveShiftResult.Fail("Only a draft can be published.");
        }

        if (shift.StudentsNeeded <= 0)
        {
            return SaveShiftResult.Fail("StudentsNeeded must be greater than zero.");
        }

        var payments = await _payments.ListByShiftIdForUpdateAsync(shift.Id, cancellationToken);
        var unfundedSlots = ShiftPublishFundingRules.FindUnfundedSlots(
            shift.StudentsNeeded,
            payments
        );
        if (unfundedSlots.Count > 0)
        {
            return SaveShiftResult.ConflictedUnfunded(
                ShiftPublishFundingRules.UnfundedMessage,
                unfundedSlots
            );
        }

        var hourlyAmount = await _shifts.GetHourlyRateAmountAsync(
            shift.HourlyRateId,
            cancellationToken
        );
        if (hourlyAmount <= 0)
        {
            return SaveShiftResult.Fail("Hourly rate was not found.");
        }

        var hours = (decimal)(shift.EndsAt - shift.StartsAt).TotalHours;
        if (hours <= 0)
        {
            return SaveShiftResult.Fail("Shift end must be after the start.");
        }

        // EscrowAmount remains an estimate only — not actual custody.
        shift.EscrowAmount = decimal.Round(
            hours * hourlyAmount * shift.StudentsNeeded,
            2,
            MidpointRounding.AwayFromZero
        );
        shift.Status = ShiftStatus.Published;
        shift.PublishedAt = DateTime.UtcNow;

        var save = await _payments.TrySaveChangesAsync(cancellationToken);
        switch (save.Outcome)
        {
            case PaymentSaveOutcome.Succeeded:
                break;

            case PaymentSaveOutcome.ConcurrencyConflict:
                _logger.LogWarning(
                    save.Exception,
                    "Concurrency conflict publishing shift {ShiftId}",
                    shift.Id
                );
                return SaveShiftResult.Conflicted(
                    "The shift or a related payment was modified by another request. Refresh and try again."
                );

            default:
                _logger.LogError(
                    save.Exception,
                    "Unexpected database error publishing shift {ShiftId}",
                    shift.Id
                );
                throw save.Exception
                    ?? new InvalidOperationException("Shift could not be published.");
        }

        var published = await _shifts.GetForEmployerAsync(
            shift.Id,
            employerUserId,
            cancellationToken
        );
        return published is null
            ? SaveShiftResult.Fail("Shift could not be published.")
            : SaveShiftResult.Ok(published);
    }

    public async Task<SaveShiftResult> UpdateAsync(
        int employerUserId,
        int shiftId,
        SaveShiftRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var lookupError = await ValidateLookupsAsync(request, cancellationToken);
        if (lookupError is not null)
        {
            return SaveShiftResult.Fail(lookupError);
        }

        var shift = await _shifts.FindForEmployerAsync(shiftId, employerUserId, cancellationToken);
        if (shift is null)
        {
            return SaveShiftResult.Missing("Shift was not found.");
        }

        var payments = await _payments.ListByShiftIdAsync(shift.Id, cancellationToken);

        var capacityConflict = ValidateCapacityReduction(
            shift.StudentsNeeded,
            request.StudentsNeeded,
            payments
        );
        if (capacityConflict is not null)
        {
            return SaveShiftResult.Conflicted(capacityConflict);
        }

        var hours = (decimal)(request.EndsAt - request.StartsAt).TotalHours;
        var pricingChanged =
            shift.StartsAt != request.StartsAt
            || shift.EndsAt != request.EndsAt
            || shift.HourlyRateId != request.HourlyRateId;

        var paymentsToReprice = new List<Payment>();
        if (shift.Status == ShiftStatus.Draft && pricingChanged)
        {
            var repriceResult = await PrepareDraftPaymentRepriceAsync(
                payments,
                hours,
                request.HourlyRateId,
                cancellationToken
            );
            if (repriceResult.ConflictMessage is not null)
            {
                return SaveShiftResult.Conflicted(repriceResult.ConflictMessage);
            }

            if (repriceResult.ErrorMessage is not null)
            {
                return SaveShiftResult.Fail(repriceResult.ErrorMessage);
            }

            paymentsToReprice.AddRange(repriceResult.PaymentsToUpdate);
        }

        decimal? escrowAmount = shift.EscrowAmount;
        if (shift.Status == ShiftStatus.Published)
        {
            var hourlyAmount = await _shifts.GetHourlyRateAmountAsync(
                request.HourlyRateId,
                cancellationToken
            );
            if (hourlyAmount <= 0 || hours <= 0)
            {
                return SaveShiftResult.Fail("Shift end must be after the start.");
            }

            escrowAmount = decimal.Round(
                hours * hourlyAmount * request.StudentsNeeded,
                2,
                MidpointRounding.AwayFromZero
            );
        }

        var scheduleChanged =
            shift.StartsAt != request.StartsAt
            || shift.EndsAt != request.EndsAt
            || !string.Equals(
                shift.FloorStation,
                request.FloorStation.Trim(),
                StringComparison.Ordinal
            );

        // Mutate only after all payment consistency checks succeed.
        shift.ShiftRoleId = request.ShiftRoleId is > 0 ? request.ShiftRoleId : null;
        shift.CustomRoleName = string.IsNullOrWhiteSpace(request.CustomRoleName)
            ? null
            : request.CustomRoleName.Trim();
        shift.StudentsNeeded = request.StudentsNeeded;
        shift.FloorStation = request.FloorStation.Trim();
        shift.StartsAt = request.StartsAt;
        shift.EndsAt = request.EndsAt;
        shift.IsUrgent = request.IsUrgent;
        shift.HourlyRateId = request.HourlyRateId;
        shift.RadiusKm = request.RadiusKm;
        shift.EscrowAmount = escrowAmount;

        await _shifts.ReplaceSkillsAsync(shift.Id, request.SkillIds, cancellationToken);

        foreach (var payment in paymentsToReprice)
        {
            await _payments.UpdateAsync(payment, cancellationToken);
        }

        // Same scoped DbContext as shift/skills — one SaveChanges commits all or none.
        var save = await _payments.TrySaveChangesAsync(cancellationToken);
        switch (save.Outcome)
        {
            case PaymentSaveOutcome.Succeeded:
                break;

            case PaymentSaveOutcome.ConcurrencyConflict:
                _logger.LogWarning(
                    save.Exception,
                    "Concurrency conflict updating shift {ShiftId} with payment repricing",
                    shift.Id
                );
                return SaveShiftResult.Fail(
                    "The shift or a related payment was modified by another request. Refresh and try again."
                );

            case PaymentSaveOutcome.UniqueConstraintViolation:
                _logger.LogError(
                    save.Exception,
                    "Unexpected unique constraint while updating shift {ShiftId}",
                    shift.Id
                );
                throw save.Exception
                    ?? new InvalidOperationException("Shift could not be updated.");

            default:
                _logger.LogError(
                    save.Exception,
                    "Unexpected database error updating shift {ShiftId}",
                    shift.Id
                );
                throw save.Exception
                    ?? new InvalidOperationException("Shift could not be updated.");
        }

        var updated = await _shifts.GetForEmployerAsync(shift.Id, employerUserId, cancellationToken);
        if (updated is null)
        {
            return SaveShiftResult.Fail("Shift could not be updated.");
        }

        // Cancel does not exist. Notify offered/hired students when a published shift changes.
        if (shift.Status == ShiftStatus.Published && scheduleChanged)
        {
            var recipients = await _shifts.ListAssignedStudentRecipientsAsync(
                shift.Id,
                cancellationToken
            );
            var title = string.IsNullOrWhiteSpace(updated.ShiftRoleName)
                ? (
                    string.IsNullOrWhiteSpace(updated.CustomRoleName)
                        ? "your shift"
                        : updated.CustomRoleName
                )
                : updated.ShiftRoleName;

            foreach (var recipient in recipients)
            {
                if (recipient.StudentUserId <= 0 || recipient.StudentUserId == employerUserId)
                {
                    continue;
                }

                await _notifications.TryDeliverAsync(
                    recipient.StudentUserId,
                    new CreateNotificationRequest
                    {
                        Title = "Shift updated",
                        Message = $"Details for {title} were updated. Review the latest schedule.",
                        Type = NotificationTypes.ShiftUpdated,
                        ReferenceId = shift.Id,
                        ReferenceType = NotificationReferenceTypes.Shift,
                    },
                    _logger,
                    cancellationToken
                );
            }
        }

        return SaveShiftResult.Ok(updated);
    }

    private static string? ValidateCapacityReduction(
        int currentStudentsNeeded,
        int requestedStudentsNeeded,
        IReadOnlyList<Payment> payments
    )
    {
        if (requestedStudentsNeeded >= currentStudentsNeeded)
        {
            return null;
        }

        var blockingSlots = payments
            .Where(payment =>
                payment.SlotNumber > requestedStudentsNeeded
                && payment.Status != PaymentStatus.Cancelled
            )
            .Select(payment => payment.SlotNumber)
            .Distinct()
            .OrderBy(slot => slot)
            .ToList();

        if (blockingSlots.Count == 0)
        {
            return null;
        }

        return $"Cannot reduce capacity to {requestedStudentsNeeded} because non-cancelled payment records exist for slot(s): {string.Join(", ", blockingSlots)}.";
    }

    private async Task<DraftRepricePreparation> PrepareDraftPaymentRepriceAsync(
        IReadOnlyList<Payment> payments,
        decimal hours,
        int hourlyRateId,
        CancellationToken cancellationToken
    )
    {
        if (hours <= 0)
        {
            return DraftRepricePreparation.Fail("Shift end must be after the start.");
        }

        var hourlyAmount = await _shifts.GetHourlyRateAmountAsync(hourlyRateId, cancellationToken);
        if (hourlyAmount <= 0)
        {
            return DraftRepricePreparation.Fail("Hourly rate was not found.");
        }

        var newAmount = decimal.Round(hours * hourlyAmount, 2, MidpointRounding.AwayFromZero);
        if (newAmount <= 0)
        {
            return DraftRepricePreparation.Fail("Payment amount must be greater than zero.");
        }

        var toUpdate = new List<Payment>();
        foreach (var payment in payments)
        {
            if (await CanSafelyRepriceAsync(payment, cancellationToken))
            {
                if (payment.Amount != newAmount || payment.Currency != "INR")
                {
                    payment.Amount = newAmount;
                    payment.Currency = "INR";
                    payment.UpdatedAt = DateTime.UtcNow;
                    toUpdate.Add(payment);
                }

                continue;
            }

            // Cancelled with attempts (or other unsafe Cancelled): leave historical amount; not active.
            if (payment.Status == PaymentStatus.Cancelled)
            {
                continue;
            }

            return DraftRepricePreparation.Conflict(
                $"Cannot change shift pricing because payment for slot {payment.SlotNumber} cannot be safely repriced (status: {payment.Status})."
            );
        }

        return DraftRepricePreparation.Ok(toUpdate);
    }

    private async Task<bool> CanSafelyRepriceAsync(
        Payment payment,
        CancellationToken cancellationToken
    )
    {
        if (
            payment.Status
            is not (PaymentStatus.Pending or PaymentStatus.Cancelled)
        )
        {
            return false;
        }

        if (payment.PaidAt is not null)
        {
            return false;
        }

        if (await _paymentAttempts.AnyByPaymentIdAsync(payment.Id, cancellationToken))
        {
            return false;
        }

        return true;
    }

    private async Task<string?> ValidateLookupsAsync(
        SaveShiftRequest request,
        CancellationToken cancellationToken
    )
    {
        if (
            request.ShiftRoleId is > 0
            && !await _shifts.ShiftRoleExistsAsync(request.ShiftRoleId.Value, cancellationToken)
        )
        {
            return "Shift role was not found.";
        }

        if (!await _shifts.HourlyRateExistsAsync(request.HourlyRateId, cancellationToken))
        {
            return "Hourly rate was not found.";
        }

        if (!await _shifts.SkillsExistAsync(request.SkillIds, cancellationToken))
        {
            return "One or more skills were not found.";
        }

        return null;
    }

    private sealed class DraftRepricePreparation
    {
        public string? ConflictMessage { get; init; }
        public string? ErrorMessage { get; init; }
        public List<Payment> PaymentsToUpdate { get; init; } = new();

        public static DraftRepricePreparation Ok(List<Payment> payments) =>
            new() { PaymentsToUpdate = payments };

        public static DraftRepricePreparation Conflict(string message) =>
            new() { ConflictMessage = message };

        public static DraftRepricePreparation Fail(string message) =>
            new() { ErrorMessage = message };
    }
}
