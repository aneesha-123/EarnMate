using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Candidates;

public class CandidateListService : ICandidateListService
{
    private readonly ICandidateListRepository _candidates;

    public CandidateListService(ICandidateListRepository candidates)
    {
        _candidates = candidates;
    }

    public Task<CandidateListResult> ListAsync(
        int employerUserId,
        CandidateListQuery query,
        CancellationToken cancellationToken = default
    )
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 50 ? 5 : query.PageSize;

        return _candidates.ListForEmployerAsync(
            employerUserId,
            new CandidateListQuery
            {
                Status = string.IsNullOrWhiteSpace(query.Status)
                    ? null
                    : query.Status.Trim().ToLowerInvariant(),
                Keyword = string.IsNullOrWhiteSpace(query.Keyword) ? null : query.Keyword.Trim(),
                CollegeId = query.CollegeId is > 0 ? query.CollegeId : null,
                Page = page,
                PageSize = pageSize,
            },
            cancellationToken
        );
    }

    public Task<CandidateDetail?> GetAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        return _candidates.GetForEmployerAsync(employerUserId, applicationId, cancellationToken);
    }

    public Task<bool> ShortlistAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        return _candidates.ShortlistAsync(employerUserId, applicationId, cancellationToken);
    }

    public Task<int> OfferAsync(
        int employerUserId,
        int applicationId,
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        if (shiftId <= 0)
        {
            return Task.FromResult(2);
        }

        return _candidates.OfferAsync(employerUserId, applicationId, shiftId, cancellationToken);
    }

    public Task<CandidateHireResult> HireAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        return _candidates.HireAsync(employerUserId, applicationId, cancellationToken);
    }

    public Task<int> DeclineAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        return _candidates.DeclineAsync(employerUserId, applicationId, cancellationToken);
    }

    public Task<CandidateInviteResult> InviteAsync(
        int employerUserId,
        int studentUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        if (studentUserId <= 0)
        {
            return Task.FromResult(new CandidateInviteResult { Updated = 2 });
        }

        if (shiftId <= 0)
        {
            return Task.FromResult(new CandidateInviteResult { Updated = 0 });
        }

        return _candidates.InviteAsync(employerUserId, studentUserId, shiftId, cancellationToken);
    }
}
