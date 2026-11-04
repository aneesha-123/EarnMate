using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Contracts;

public interface IStudentApplicationRepository
{
    Task<StudentApplyResult> ApplyAsync(
        int studentUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    );

    Task<StudentApplicationListResult> ListForStudentAsync(
        int studentUserId,
        StudentApplicationListQuery query,
        CancellationToken cancellationToken = default
    );

    Task<int> OfferAcceptAsync(
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );
}
