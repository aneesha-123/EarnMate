using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Students;

public interface IStudentApplicationService
{
    Task<StudentApplyResult> ApplyAsync(
        int studentUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    );

    Task<StudentApplicationListResult> ListAsync(
        int studentUserId,
        StudentApplicationListQuery query,
        CancellationToken cancellationToken = default
    );

    Task<int> OfferAcceptAsync(
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );

    // Read the QR for a hired application. Does not create one.
    Task<CandidateQrResult?> GetQrAsync(
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );
}
