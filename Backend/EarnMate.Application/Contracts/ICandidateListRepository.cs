using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Contracts;

public interface ICandidateListRepository
{
    Task<CandidateListResult> ListForEmployerAsync(
        int employerUserId,
        CandidateListQuery query,
        CancellationToken cancellationToken = default
    );

    Task<CandidateDetail?> GetForEmployerAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );

    Task<bool> ShortlistAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );

    Task<int> OfferAsync(
        int employerUserId,
        int applicationId,
        int shiftId,
        CancellationToken cancellationToken = default
    );

    Task<CandidateHireResult> HireAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );

    Task<int> DeclineAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );

    Task<CandidateInviteResult> InviteAsync(
        int employerUserId,
        int studentUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    );

    Task<CandidateQrContextRow?> GetQrContextAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );

    Task<string?> GetCheckInProtectedTokenAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );

    Task<bool> SaveCheckInCodeAsync(
        int employerUserId,
        int studentUserId,
        int shiftId,
        int applicationId,
        string tokenHash,
        string protectedToken,
        CancellationToken cancellationToken = default
    );
}
