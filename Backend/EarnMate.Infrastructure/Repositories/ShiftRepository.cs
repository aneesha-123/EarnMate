using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Shift;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories;

public class ShiftRepository : Repository<Shift>, IShiftRepository
{
    public ShiftRepository(EarnMateDbContext db)
        : base(db) { }

    public Task<bool> EmployerExistsAsync(
        int employerUserId,
        CancellationToken cancellationToken = default
    )
    {
        return Db.EmployerProfiles.AnyAsync(
            profile => profile.UserId == employerUserId,
            cancellationToken
        );
    }

    public Task<bool> ShiftRoleExistsAsync(
        int roleId,
        CancellationToken cancellationToken = default
    )
    {
        return Db.ShiftRoles.AnyAsync(role => role.Id == roleId, cancellationToken);
    }

    public Task<bool> HourlyRateExistsAsync(
        int rateId,
        CancellationToken cancellationToken = default
    )
    {
        return Db.HourlyRates.AnyAsync(rate => rate.Id == rateId, cancellationToken);
    }

    public async Task<bool> SkillsExistAsync(
        IReadOnlyCollection<int> skillIds,
        CancellationToken cancellationToken = default
    )
    {
        var ids = skillIds.Distinct().ToList();
        var found = await Db.Skills.CountAsync(skill => ids.Contains(skill.Id), cancellationToken);
        return found == ids.Count;
    }

    public Task<Shift?> FindForEmployerAsync(
        int shiftId,
        int employerUserId,
        CancellationToken cancellationToken = default
    )
    {
        return Db.Shifts.FirstOrDefaultAsync(
            shift => shift.Id == shiftId && shift.EmployerUserId == employerUserId,
            cancellationToken
        );
    }

    public async Task<int> GetHourlyRateAmountAsync(
        int rateId,
        CancellationToken cancellationToken = default
    )
    {
        return await Db
            .HourlyRates.Where(rate => rate.Id == rateId)
            .Select(rate => rate.Amount)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<ShiftResponse?> GetForEmployerAsync(
        int shiftId,
        int employerUserId,
        CancellationToken cancellationToken = default
    )
    {
        return Db
            .Shifts.Where(shift => shift.Id == shiftId && shift.EmployerUserId == employerUserId)
            .Select(shift => new ShiftResponse
            {
                Id = shift.Id,
                ShiftRoleId = shift.ShiftRoleId,
                ShiftRoleName = Db
                    .ShiftRoles.Where(role => role.Id == shift.ShiftRoleId)
                    .Select(role => role.Name)
                    .FirstOrDefault(),
                CustomRoleName = shift.CustomRoleName,
                StudentsNeeded = shift.StudentsNeeded,
                FloorStation = shift.FloorStation,
                StartsAt = shift.StartsAt,
                EndsAt = shift.EndsAt,
                IsUrgent = shift.IsUrgent,
                HourlyRateId = shift.HourlyRateId,
                HourlyRateAmount = Db
                    .HourlyRates.Where(rate => rate.Id == shift.HourlyRateId)
                    .Select(rate => rate.Amount)
                    .FirstOrDefault(),
                RadiusKm = shift.RadiusKm,
                EscrowAmount = shift.EscrowAmount,
                Status = shift.Status == ShiftStatus.Published ? "Published" : "Draft",
                PublishedAt = shift.PublishedAt,
                Skills = shift
                    .Skills.Join(
                        Db.Skills,
                        link => link.SkillId,
                        skill => skill.Id,
                        (link, skill) => new LookupItem { Id = skill.Id, Name = skill.Name }
                    )
                    .ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);
    }
}
