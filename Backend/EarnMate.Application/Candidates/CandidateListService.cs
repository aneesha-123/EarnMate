using EarnMate.Application.Auth;
using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Candidates;

public class CandidateListService : ICandidateListService
{
    private readonly ICandidateListRepository _candidates;
    private readonly ICheckInTokenProtector _tokens;

    public CandidateListService(ICandidateListRepository candidates, ICheckInTokenProtector tokens)
    {
        _candidates = candidates;
        _tokens = tokens;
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

    public async Task<CandidateQrResult?> GetQrAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var context = await _candidates.GetQrContextAsync(employerUserId, applicationId, cancellationToken);
        if (context is null || context.Status != 4 || context.HiredAt is null)
        {
            return null;
        }

        var protectedToken = await _candidates.GetCheckInProtectedTokenAsync(
            employerUserId,
            applicationId,
            cancellationToken
        );
        if (protectedToken is null)
        {
            return new CandidateQrResult
            {
                Generated = false,
                StudentName = context.FullName,
                ShiftTitle = string.IsNullOrWhiteSpace(context.RoleName) ? "Shift" : context.RoleName,
            };
        }

        return Open(context, protectedToken, created: false);
    }

    public async Task<(CandidateQrIssueStatus Status, CandidateQrResult? Qr)> IssueQrAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var context = await _candidates.GetQrContextAsync(employerUserId, applicationId, cancellationToken);
        if (context is null)
        {
            return (CandidateQrIssueStatus.Missing, null);
        }

        if (context.Status != 4 || context.HiredAt is null)
        {
            return (CandidateQrIssueStatus.NotHired, null);
        }

        var existing = await _candidates.GetCheckInProtectedTokenAsync(
            employerUserId,
            applicationId,
            cancellationToken
        );
        if (existing is not null)
        {
            return (CandidateQrIssueStatus.Ready, Open(context, existing, created: false));
        }

        var token = RefreshTokenFactory.CreatePlainToken();
        var saved = await _candidates.SaveCheckInCodeAsync(
            employerUserId,
            context.StudentUserId,
            context.ShiftId,
            context.ApplicationId,
            RefreshTokenFactory.Hash(token),
            _tokens.Protect(token),
            cancellationToken
        );
        if (!saved)
        {
            var stored = await _candidates.GetCheckInProtectedTokenAsync(
                employerUserId,
                applicationId,
                cancellationToken
            );
            if (stored is null)
            {
                return (CandidateQrIssueStatus.Missing, null);
            }

            return (CandidateQrIssueStatus.Ready, Open(context, stored, created: false));
        }

        return (CandidateQrIssueStatus.Ready, new CandidateQrResult
        {
            Generated = true,
            Created = true,
            Token = token,
            StudentName = context.FullName,
            ShiftTitle = string.IsNullOrWhiteSpace(context.RoleName) ? "Shift" : context.RoleName,
        });
    }

    private CandidateQrResult Open(CandidateQrContextRow context, string protectedToken, bool created)
    {
        return new CandidateQrResult
        {
            Generated = true,
            Created = created,
            Token = _tokens.Unprotect(protectedToken),
            StudentName = context.FullName,
            ShiftTitle = string.IsNullOrWhiteSpace(context.RoleName) ? "Shift" : context.RoleName,
        };
    }
}
