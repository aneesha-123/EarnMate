using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Candidates;

public interface ICandidateListService
{
    Task<CandidateListResult> ListAsync(
        int employerUserId,
        CandidateListQuery query,
        CancellationToken cancellationToken = default
    );

    Task<CandidateDetail?> GetAsync(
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

    Task<CandidateQrResult?> GetQrAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );

    Task<(CandidateQrIssueStatus Status, CandidateQrResult? Qr)> IssueQrAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );
}
