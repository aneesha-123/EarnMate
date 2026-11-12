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

    // Hired-application facts for this student: ids, status, name, shift title.
    Task<CandidateQrContextRow?> GetQrContextAsync(
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );

    // Encrypted token for an existing QR. Null when the employer has not generated one.
    Task<string?> GetCheckInProtectedTokenAsync(
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );

    Task<ApplicationNotifyContextRow?> GetNotifyContextForStudentAsync(
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );
}
