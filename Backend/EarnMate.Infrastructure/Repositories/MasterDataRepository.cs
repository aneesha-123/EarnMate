using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories
{
    public class MasterDataRepository : IMasterDataRepository
    {
        private readonly EarnMateDbContext _Db;

        public MasterDataRepository(EarnMateDbContext Db)
        {
            _Db = Db;
        }

        public async Task<IReadOnlyList<LookupItem>> GetCollegesAsync(
            CancellationToken cancellationToken = default
        )
        {
            var colleges = await _Db
                .Colleges.OrderBy(college => college.Name)
                .Select(college => new LookupItem { Id = college.Id, Name = college.Name })
                .ToListAsync(cancellationToken);
            return colleges;
        }

        public async Task<IReadOnlyList<LookupItem>> GetCoursesAsync(
            CancellationToken cancellationToken = default
        )
        {
            return await _Db
                .Courses.OrderBy(course => course.Name)
                .Select(course => new LookupItem { Id = course.Id, Name = course.Name })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupItem>> GetSemestersAsync(
            CancellationToken cancellationToken = default
        )
        {
            var semesterList = await _Db
                .Semesters.OrderBy(sem => sem.Number)
                .Select(sem => new LookupItem
                {
                    Id = sem.Id,
                    Name = sem.Name,
                    Number = sem.Number,
                })
                .ToListAsync(cancellationToken);
            return semesterList;
        }

        public async Task<IReadOnlyList<LookupItem>> GetBusinessCategoriesAsync(
            CancellationToken cancellationToken = default
        )
        {
            return await _Db
                .BusinessCategories.OrderBy(category => category.Name)
                .Select(category => new LookupItem { Id = category.Id, Name = category.Name })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupItem>> GetHubsAsync(
            CancellationToken cancellationToken = default
        )
        {
            return await _Db
                .Hubs.OrderBy(hub => hub.Name)
                .Select(hub => new LookupItem { Id = hub.Id, Name = hub.Name })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupItem>> GetShiftRolesAsync(
            CancellationToken cancellationToken = default
        )
        {
            return await _Db
                .ShiftRoles.OrderBy(role => role.Id)
                .Select(role => new LookupItem { Id = role.Id, Name = role.Name })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupItem>> GetSkillsAsync(
            CancellationToken cancellationToken = default
        )
        {
            return await _Db
                .Skills.OrderBy(skill => skill.Id)
                .Select(skill => new LookupItem { Id = skill.Id, Name = skill.Name })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<HourlyRateItem>> GetHourlyRatesAsync(
            CancellationToken cancellationToken = default
        )
        {
            return await _Db
                .HourlyRates.OrderBy(rate => rate.Amount)
                .Select(rate => new HourlyRateItem
                {
                    Id = rate.Id,
                    Amount = rate.Amount,
                    IsRecommended = rate.IsRecommended,
                })
                .ToListAsync(cancellationToken);
        }
    }
}
