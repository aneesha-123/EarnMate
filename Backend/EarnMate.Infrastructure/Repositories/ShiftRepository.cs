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

    public Task<Shift?> FindForEmployerForUpdateAsync(
        int shiftId,
        int employerUserId,
        CancellationToken cancellationToken = default
    )
    {
        return Db
            .Shifts.FromSqlInterpolated(
                $"""
                SELECT *
                FROM dbo.Shift WITH (UPDLOCK, ROWLOCK)
                WHERE Id = {shiftId} AND EmployerUserId = {employerUserId}
                """
            )
            .FirstOrDefaultAsync(cancellationToken);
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

    public async Task<IReadOnlyList<EmployerShiftSummary>> ListForEmployerAsync(
        int employerUserId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await (
            from shift in Db.Shifts
            where shift.EmployerUserId == employerUserId
            join profile in Db.EmployerProfiles on shift.EmployerUserId equals profile.UserId
            join category in Db.BusinessCategories on profile.BusinessCategoryId equals category.Id
            join hub in Db.Hubs on profile.HubId equals hub.Id
            join rate in Db.HourlyRates on shift.HourlyRateId equals rate.Id
            join role in Db.ShiftRoles on shift.ShiftRoleId equals role.Id into roleJoin
            from role in roleJoin.DefaultIfEmpty()
            orderby shift.StartsAt descending
            select new
            {
                shift.Id,
                shift.CustomRoleName,
                RoleName = (string?)role.Name,
                CategoryName = category.Name,
                HubName = hub.Name,
                shift.FloorStation,
                HourlyRateAmount = rate.Amount,
                shift.EscrowAmount,
                shift.StartsAt,
                shift.Status,
            }
        ).ToListAsync(cancellationToken);

        return rows
            .Select(row => new EmployerShiftSummary
            {
                Id = row.Id,
                Title = string.IsNullOrWhiteSpace(row.CustomRoleName)
                    ? row.RoleName ?? "Shift"
                    : row.CustomRoleName,
                CategoryName = row.CategoryName,
                Location = row.HubName + " · " + row.FloorStation,
                HourlyRateAmount = row.HourlyRateAmount,
                EscrowAmount = row.EscrowAmount,
                StartsAt = row.StartsAt,
                Status = row.Status == ShiftStatus.Published ? "Published" : "Draft",
            })
            .ToList();
    }

    public async Task ReplaceSkillsAsync(
        int shiftId,
        IReadOnlyCollection<int> skillIds,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await Db
            .ShiftSkills.Where(link => link.ShiftId == shiftId)
            .ToListAsync(cancellationToken);
        Db.ShiftSkills.RemoveRange(existing);

        foreach (var skillId in skillIds.Distinct())
        {
            Db.ShiftSkills.Add(new ShiftSkill { ShiftId = shiftId, SkillId = skillId });
        }
    }

    public Task<int?> GetEmployerUserIdByShiftIdAsync(
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        return Db
            .Shifts.AsNoTracking()
            .Where(shift => shift.Id == shiftId)
            .Select(shift => (int?)shift.EmployerUserId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ShiftAssigneeNotifyRow>> ListAssignedStudentRecipientsAsync(
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        // Status 4 = hired, 6 = offered (see StudentApplicationList mapping).
        var rows = await Db.Set<ShiftAssigneeNotifyRow>()
            .FromSqlInterpolated(
                $"""
                SELECT
                    a.StudentUserId,
                    a.Id AS ApplicationId
                FROM dbo.ShiftApplication AS a
                WHERE a.ShiftId = {shiftId}
                  AND a.Status IN (4, 6)
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows;
    }
}
