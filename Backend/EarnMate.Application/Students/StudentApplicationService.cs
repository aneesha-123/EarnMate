using EarnMate.Application.Candidates;
using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Notifications;
using Microsoft.Extensions.Logging;

namespace EarnMate.Application.Students;

public class StudentApplicationService : IStudentApplicationService
{
    private readonly IStudentApplicationRepository _applications;
    private readonly IShiftRepository _shifts;
    private readonly ICheckInTokenProtector _tokens;
    private readonly INotificationDeliveryService _notifications;
    private readonly ILogger<StudentApplicationService> _logger;

    public StudentApplicationService(
        IStudentApplicationRepository applications,
        IShiftRepository shifts,
        ICheckInTokenProtector tokens,
        INotificationDeliveryService notifications,
        ILogger<StudentApplicationService> logger
    )
    {
        _applications = applications;
        _shifts = shifts;
        _tokens = tokens;
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<StudentApplyResult> ApplyAsync(
        int studentUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        if (shiftId <= 0)
        {
            return new StudentApplyResult { Updated = 0 };
        }

        var result = await _applications.ApplyAsync(studentUserId, shiftId, cancellationToken);
        if (result.Updated != 1)
        {
            return result;
        }

        // Employer is not the actor; notify shop owner about the new application.
        var employerUserId = await _shifts.GetEmployerUserIdByShiftIdAsync(
            shiftId,
            cancellationToken
        );
        if (employerUserId is > 0)
        {
            await _notifications.TryDeliverAsync(
                employerUserId.Value,
                new CreateNotificationRequest
                {
                    Title = "New application",
                    Message = "A student applied to your shift.",
                    Type = NotificationTypes.ApplicationSubmitted,
                    ReferenceId = result.ApplicationId ?? shiftId,
                    ReferenceType = result.ApplicationId is > 0
                        ? NotificationReferenceTypes.ShiftApplication
                        : NotificationReferenceTypes.Shift,
                },
                _logger,
                cancellationToken
            );
        }

        return result;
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

    public async Task<int> OfferAcceptAsync(
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        if (applicationId <= 0)
        {
            return 0;
        }

        var updated = await _applications.OfferAcceptAsync(
            studentUserId,
            applicationId,
            cancellationToken
        );
        if (updated != 1)
        {
            return updated;
        }

        var context = await _applications.GetNotifyContextForStudentAsync(
            studentUserId,
            applicationId,
            cancellationToken
        );
        if (context is null || context.EmployerUserId <= 0)
        {
            return updated;
        }

        var shiftTitle = string.IsNullOrWhiteSpace(context.RoleName) ? "your shift" : context.RoleName;
        await _notifications.TryDeliverAsync(
            context.EmployerUserId,
            new CreateNotificationRequest
            {
                Title = "Offer accepted",
                Message = $"A student accepted the offer for {shiftTitle}.",
                Type = NotificationTypes.OfferAccepted,
                ReferenceId = applicationId,
                ReferenceType = NotificationReferenceTypes.ShiftApplication,
            },
            _logger,
            cancellationToken
        );

        return updated;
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
