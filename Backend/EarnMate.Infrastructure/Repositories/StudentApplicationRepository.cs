using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories;

public class StudentApplicationRepository : IStudentApplicationRepository
{
    private readonly EarnMateDbContext _db;

    public StudentApplicationRepository(EarnMateDbContext db)
    {
        _db = db;
    }

    public async Task<StudentApplyResult> ApplyAsync(
        int studentUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db
            .Set<StudentApplyRow>()
            .FromSqlInterpolated(
                $"""
                EXEC dbo.StudentApply
                    @StudentUserId = {studentUserId},
                    @ShiftId = {shiftId}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var row = rows.FirstOrDefault();
        return new StudentApplyResult
        {
            Updated = row?.Updated ?? 0,
            ApplicationId = row?.ApplicationId,
        };
    }
}
