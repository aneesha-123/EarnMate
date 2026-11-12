using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Notifications;
using EarnMate.Domain.Entities.Shift;
using Microsoft.Extensions.Logging;

namespace EarnMate.Application.Shifts;

public class ShiftService : IShiftService
{
    private readonly IShiftRepository _shifts;
    private readonly INotificationDeliveryService _notifications;
    private readonly ILogger<ShiftService> _logger;

    public ShiftService(
        IShiftRepository shifts,
        INotificationDeliveryService notifications,
        ILogger<ShiftService> logger
    )
    {
        _shifts = shifts;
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

    public async Task<SaveShiftResult> PublishAsync(
        int employerUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        var shift = await _shifts.FindForEmployerAsync(shiftId, employerUserId, cancellationToken);
        if (shift is null)
        {
            return SaveShiftResult.Missing("Shift was not found.");
        }

        if (shift.Status != ShiftStatus.Draft)
        {
            return SaveShiftResult.Fail("Only a draft can be published.");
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

        shift.EscrowAmount = decimal.Round(
            hours * hourlyAmount * shift.StudentsNeeded,
            2,
            MidpointRounding.AwayFromZero
        );
        shift.Status = ShiftStatus.Published;
        shift.PublishedAt = DateTime.UtcNow;
        await _shifts.SaveChangesAsync(cancellationToken);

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

        var hours = (decimal)(request.EndsAt - request.StartsAt).TotalHours;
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
        await _shifts.SaveChangesAsync(cancellationToken);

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
}
