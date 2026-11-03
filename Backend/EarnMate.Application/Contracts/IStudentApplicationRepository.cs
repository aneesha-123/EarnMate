using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Contracts;

public interface IStudentApplicationRepository
{
    Task<StudentApplyResult> ApplyAsync(
        int studentUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    );
}
