using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Students;

public class StudentApplicationService : IStudentApplicationService
{
    private readonly IStudentApplicationRepository _applications;

    public StudentApplicationService(IStudentApplicationRepository applications)
    {
        _applications = applications;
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
}
