using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories;

public class ShiftListRepository : IShiftListRepository
{
    private readonly EarnMateDbContext _db;

    public ShiftListRepository(EarnMateDbContext db)
    {
        _db = db;
    }

    public async Task<ShiftListResult> ListPublishedAsync(
        ShiftListQuery query,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db
            .Set<ShiftListRow>()
            .FromSqlInterpolated(
                $"""
                EXEC dbo.ShiftList
                    @Keyword = {query.Keyword},
                    @HubId = {query.HubId},
                    @BusinessCategoryId = {query.BusinessCategoryId},
                    @MinRate = {query.MinRate},
                    @MaxRate = {query.MaxRate},
                    @Window = {query.Window},
                    @Page = {query.Page},
                    @PageSize = {query.PageSize},
                    @StudentUserId = {query.StudentUserId}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return new ShiftListResult
        {
            TotalCount = rows.FirstOrDefault()?.TotalCount ?? 0,
            Items = rows
                .Select(row => new ShiftListItem
                {
                    Id = row.Id,
                    RoleName = row.RoleName,
                    BusinessName = row.BusinessName,
                    HubName = row.HubName,
                    CategoryName = row.CategoryName,
                    FloorStation = row.FloorStation,
                    StartsAt = row.StartsAt,
                    EndsAt = row.EndsAt,
                    IsUrgent = row.IsUrgent,
                    HourlyRateAmount = row.HourlyRateAmount,
                    RadiusKm = row.RadiusKm,
                    EscrowAmount = row.EscrowAmount,
                    SkillNames = row.SkillNames ?? string.Empty,
                    HasApplied = row.HasApplied,
                })
                .ToList(),
        };
    }
}
