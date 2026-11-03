using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Students;

public interface IStudentApplicationService
{
    Task<StudentApplyResult> ApplyAsync(
        int studentUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    );
}
