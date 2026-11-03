using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Students;

public class StudentApplicationService : IStudentApplicationService
{
    private readonly IStudentApplicationRepository _applications;

    public StudentApplicationService(IStudentApplicationRepository applications)
    {
        _applications = applications;
    }

    public Task<StudentApplyResult> ApplyAsync(
        int studentUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        if (shiftId <= 0)
        {
            return Task.FromResult(new StudentApplyResult { Updated = 0 });
        }

        return _applications.ApplyAsync(studentUserId, shiftId, cancellationToken);
    }
}
