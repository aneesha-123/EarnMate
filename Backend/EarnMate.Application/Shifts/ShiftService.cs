using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Shift;

namespace EarnMate.Application.Shifts;

public class ShiftService : IShiftService
{
    private readonly IShiftRepository _shifts;

    public ShiftService(IShiftRepository shifts)
    {
        _shifts = shifts;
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

        if (
            request.ShiftRoleId is > 0
            && !await _shifts.ShiftRoleExistsAsync(request.ShiftRoleId.Value, cancellationToken)
        )
        {
            return SaveShiftResult.Fail("Shift role was not found.");
        }

        if (!await _shifts.HourlyRateExistsAsync(request.HourlyRateId, cancellationToken))
        {
            return SaveShiftResult.Fail("Hourly rate was not found.");
        }

        if (!await _shifts.SkillsExistAsync(request.SkillIds, cancellationToken))
        {
            return SaveShiftResult.Fail("One or more skills were not found.");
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
}
