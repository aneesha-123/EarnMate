using EarnMate.Application.Candidates;
using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Students;

public class StudentApplicationService : IStudentApplicationService
{
    private readonly IStudentApplicationRepository _applications;
    private readonly ICheckInTokenProtector _tokens;

    public StudentApplicationService(
        IStudentApplicationRepository applications,
        ICheckInTokenProtector tokens
    )
    {
        _applications = applications;
        _tokens = tokens;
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

    public Task<StudentApplicationListResult> ListAsync(
        int studentUserId,
        StudentApplicationListQuery query,
        CancellationToken cancellationToken = default
    )
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 50 ? 5 : query.PageSize;

        return _applications.ListForStudentAsync(
            studentUserId,
            new StudentApplicationListQuery
            {
                Status = string.IsNullOrWhiteSpace(query.Status)
                    ? null
                    : query.Status.Trim().ToLowerInvariant(),
                Keyword = string.IsNullOrWhiteSpace(query.Keyword) ? null : query.Keyword.Trim(),
                Page = page,
                PageSize = pageSize,
            },
            cancellationToken
        );
    }

    public Task<int> OfferAcceptAsync(
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        if (applicationId <= 0)
        {
            return Task.FromResult(0);
        }

        return _applications.OfferAcceptAsync(studentUserId, applicationId, cancellationToken);
    }

    // GET /applications/{id}/qr. Hired applications with no row return generated=false and no token.
    public async Task<CandidateQrResult?> GetQrAsync(
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var context = await _applications.GetQrContextAsync(
            studentUserId,
            applicationId,
            cancellationToken
        );
        // Status 4 and HiredAt are set together when the wage is placed in escrow.
        if (context is null || context.Status != 4 || context.HiredAt is null)
        {
            return null;
        }

        var protectedToken = await _applications.GetCheckInProtectedTokenAsync(
            studentUserId,
            applicationId,
            cancellationToken
        );
        var shiftTitle = string.IsNullOrWhiteSpace(context.RoleName) ? "Shift" : context.RoleName;
        if (protectedToken is null)
        {
            return new CandidateQrResult
            {
                Generated = false,
                StudentName = context.FullName,
                ShiftTitle = shiftTitle,
            };
        }

        return new CandidateQrResult
        {
            Generated = true,
            Created = false,
            Token = _tokens.Unprotect(protectedToken),
            StudentName = context.FullName,
            ShiftTitle = shiftTitle,
        };
    }
}
