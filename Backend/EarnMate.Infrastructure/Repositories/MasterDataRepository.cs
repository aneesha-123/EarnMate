using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EarnMate.Infrastructure.Repositories
{
    public class MasterDataRepository : IMasterDataRepository
    {
        private readonly EarnMateDbContext _Db;
        public MasterDataRepository(EarnMateDbContext Db)
        {
            _Db = Db;
        }
        public async Task<IReadOnlyList<LookupItem>> GetCollegesAsync (CancellationToken cancellationToken=default)
        {
            var colleges = await _Db.Colleges
                            .OrderBy(college => college.Name)
                            .Select(college => new LookupItem { Id = college.Id, Name = college.Name })
                            .ToListAsync(cancellationToken);
            return colleges;
        }

        public async Task<IReadOnlyList<LookupItem>> GetCoursesAsync(CancellationToken cancellationToken = default)
        {
            return await _Db.Courses
                .OrderBy(course => course.Name)
                .Select(course => new LookupItem { Id = course.Id, Name = course.Name })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupItem>> GetSemestersAsync (CancellationToken cancellationToken=default)
        {
            var semesterList = await _Db.Semesters
                                .OrderBy(sem => sem.Number)
                                .Select(sem => new LookupItem
                                {
                                    Id = sem.Id,
                                    Name = sem.Name,
                                    Number = sem.Number
                                })
                                .ToListAsync(cancellationToken);
            return semesterList;
        }
    }
}
