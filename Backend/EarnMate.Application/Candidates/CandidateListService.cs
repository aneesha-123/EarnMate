using EarnMate.Application.Auth;
using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Notifications;
using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Shift;
using Microsoft.Extensions.Logging;

namespace EarnMate.Application.Candidates;

public class CandidateListService : ICandidateListService
{
    private const byte ApplicationStatusHired = 4;
    private const byte ApplicationStatusOffered = 6;

    private readonly ICandidateListRepository _candidates;
    private readonly IPaymentRepository _payments;
    private readonly IAppDbTransaction _transactions;
    private readonly ICheckInTokenProtector _tokens;
    private readonly INotificationDeliveryService _notifications;
    private readonly ILogger<CandidateListService> _logger;

    public CandidateListService(
        ICandidateListRepository candidates,
        IPaymentRepository payments,
        IAppDbTransaction transactions,
        ICheckInTokenProtector tokens,
        INotificationDeliveryService notifications,
        ILogger<CandidateListService> logger
    )
    {
        _candidates = candidates;
        _payments = payments;
        _transactions = transactions;
        _tokens = tokens;
        _notifications = notifications;
        _logger = logger;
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

    public async Task<int> OfferAsync(
        int employerUserId,
        int applicationId,
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        if (shiftId <= 0)
        {
            return 2;
        }

        var detail = await _candidates.GetForEmployerAsync(
            employerUserId,
            applicationId,
            cancellationToken
        );
        var result = await _candidates.OfferAsync(
            employerUserId,
            applicationId,
            shiftId,
            cancellationToken
        );
        if (result != 1 || detail is null || detail.StudentUserId <= 0)
        {
            return result;
        }

        var shiftTitle = string.IsNullOrWhiteSpace(detail.RoleName) ? "a shift" : detail.RoleName;
        await _notifications.TryDeliverAsync(
            detail.StudentUserId,
            new CreateNotificationRequest
            {
                Title = "Shift offer received",
                Message = $"You received an offer for {shiftTitle}.",
                Type = NotificationTypes.ApplicationOffer,
                ReferenceId = applicationId,
                ReferenceType = NotificationReferenceTypes.ShiftApplication,
            },
            _logger,
            cancellationToken
        );

        return result;
    }

    public async Task<CandidateHireResult> HireAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var detail = await _candidates.GetForEmployerAsync(
            employerUserId,
            applicationId,
            cancellationToken
        );

        CandidateHireResult result;
        try
        {
            result = await _transactions.ExecuteSerializableAsync(
                ct => HireInsideTransactionAsync(employerUserId, applicationId, ct),
                cancellationToken
            );
        }
        catch (InvalidOperationException ex)
            when (ex.Message.Contains("rolling back", StringComparison.Ordinal))
        {
            _logger.LogWarning(
                ex,
                "Hire rolled back for ApplicationId {ApplicationId}",
                applicationId
            );
            return CandidateHireResult.ConcurrencyConflict();
        }

        if (result.Updated != 1 || detail is null || detail.StudentUserId <= 0)
        {
            return result;
        }

        var shiftTitle = string.IsNullOrWhiteSpace(detail.RoleName) ? "your shift" : detail.RoleName;
        var escrow = result.EscrowAmount;
        var escrowText =
            escrow is > 0
                ? $" Wage escrow is set{(escrow.HasValue ? $" ({escrow.Value:0.##})" : string.Empty)}."
                : string.Empty;
        var slotText =
            result.SlotNumber is > 0 ? $" Payment slot {result.SlotNumber} was allocated." : string.Empty;

        // Allocation binds the funded slot — it is not a student payout or settlement.
        await _notifications.TryDeliverAsync(
            detail.StudentUserId,
            new CreateNotificationRequest
            {
                Title = "You’re hired",
                Message = $"You were hired for {shiftTitle}.{escrowText}{slotText}",
                Type = NotificationTypes.ApplicationHired,
                ReferenceId = applicationId,
                ReferenceType = NotificationReferenceTypes.ShiftApplication,
            },
            _logger,
            cancellationToken
        );

        return result;
    }

    private async Task<CandidateHireResult> HireInsideTransactionAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken
    )
    {
        var context = await _candidates.GetHireLockContextAsync(
            employerUserId,
            applicationId,
            cancellationToken
        );
        if (context is null)
        {
            return CandidateHireResult.NotFound();
        }

        if (context.ApplicationStatus == ApplicationStatusHired)
        {
            return CandidateHireResult.AlreadyHired();
        }

        if (
            context.ApplicationStatus != ApplicationStatusOffered
            || context.ShiftStatus != (int)ShiftStatus.Published
        )
        {
            return CandidateHireResult.InvalidState();
        }

        if (context.AcceptedAt is null)
        {
            return CandidateHireResult.NotAccepted();
        }

        if (context.StudentsNeeded <= 0)
        {
            return CandidateHireResult.CapacityFull();
        }

        if (
            await _candidates.IsStudentHiredOnShiftAsync(
                context.ShiftId,
                context.StudentUserId,
                cancellationToken
            )
        )
        {
            return CandidateHireResult.StudentAlreadyHired();
        }

        var hiredCount = await _candidates.CountHiredApplicationsForShiftAsync(
            context.ShiftId,
            cancellationToken
        );
        if (hiredCount >= context.StudentsNeeded)
        {
            return CandidateHireResult.CapacityFull();
        }

        var payments = await _payments.ListByShiftIdForUpdateAsync(
            context.ShiftId,
            cancellationToken
        );
        if (
            PaymentSlotAllocationRules.StudentOrApplicationAlreadyAllocated(
                payments,
                context.StudentUserId,
                applicationId
            )
        )
        {
            return CandidateHireResult.StudentAlreadyHired();
        }

        // Allocate the funded slot first, then mark hired. Either failure rolls both back
        // via the ambient serializable transaction.
        var allocated = await _payments.TryAllocateLowestAvailableFundedSlotAsync(
            context.ShiftId,
            context.StudentsNeeded,
            context.StudentUserId,
            applicationId,
            cancellationToken
        );
        if (allocated is null)
        {
            return CandidateHireResult.NoFundedSlot();
        }

        var marked = await _candidates.TryMarkApplicationHiredAsync(
            applicationId,
            cancellationToken
        );
        if (!marked)
        {
            // Payment row was updated in this transaction — abort so allocation is not committed.
            throw new InvalidOperationException(
                "Application hire mark failed after payment allocation — rolling back."
            );
        }

        var hours = (decimal)(context.EndsAt - context.StartsAt).TotalSeconds / 3600m;
        var escrowAmount = decimal.Round(
            hours * context.HourlyRateAmount,
            2,
            MidpointRounding.AwayFromZero
        );

        return CandidateHireResult.Ok(
            applicationId,
            context.StudentUserId,
            context.ShiftId,
            allocated.PaymentId,
            allocated.SlotNumber,
            escrowAmount
        );
    }

    public async Task<int> DeclineAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var detail = await _candidates.GetForEmployerAsync(
            employerUserId,
            applicationId,
            cancellationToken
        );
        var result = await _candidates.DeclineAsync(
            employerUserId,
            applicationId,
            cancellationToken
        );
        if (result != 1 || detail is null || detail.StudentUserId <= 0)
        {
            return result;
        }

        var shiftTitle = string.IsNullOrWhiteSpace(detail.RoleName) ? "a shift" : detail.RoleName;
        await _notifications.TryDeliverAsync(
            detail.StudentUserId,
            new CreateNotificationRequest
            {
                Title = "Application declined",
                Message = $"Your application for {shiftTitle} was declined.",
                Type = NotificationTypes.ApplicationRejected,
                ReferenceId = applicationId,
                ReferenceType = NotificationReferenceTypes.ShiftApplication,
            },
            _logger,
            cancellationToken
        );

        return result;
    }

    public async Task<CandidateInviteResult> InviteAsync(
        int employerUserId,
        int studentUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        if (studentUserId <= 0)
        {
            return new CandidateInviteResult { Updated = 2 };
        }

        if (shiftId <= 0)
        {
            return new CandidateInviteResult { Updated = 0 };
        }

        var result = await _candidates.InviteAsync(
            employerUserId,
            studentUserId,
            shiftId,
            cancellationToken
        );
        if (result.Updated != 1)
        {
            return result;
        }

        string shiftTitle = "a shift";
        if (result.ApplicationId is > 0)
        {
            var detail = await _candidates.GetForEmployerAsync(
                employerUserId,
                result.ApplicationId.Value,
                cancellationToken
            );
            if (!string.IsNullOrWhiteSpace(detail?.RoleName))
            {
                shiftTitle = detail.RoleName;
            }
        }

        await _notifications.TryDeliverAsync(
            studentUserId,
            new CreateNotificationRequest
            {
                Title = "Shift offer received",
                Message = $"You received an invite/offer for {shiftTitle}.",
                Type = NotificationTypes.ApplicationOffer,
                ReferenceId = result.ApplicationId,
                ReferenceType = NotificationReferenceTypes.ShiftApplication,
            },
            _logger,
            cancellationToken
        );

        return result;
    }

    // GET /qr. Hired applications with no row return generated=false and no token.
    public async Task<CandidateQrResult?> GetQrAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var context = await _candidates.GetQrContextAsync(employerUserId, applicationId, cancellationToken);
        // Status 4 and HiredAt are set together when the wage is placed in escrow.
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

    // POST /qr. Creates the token once, then always returns that same code.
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

        // 32 random bytes. This plain value is the only text encoded in the QR image.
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
        // Unique indexes can reject a second insert. Return the row that won the race.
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

    // POST /qr/regenerate. Always creates a fresh token for a hired student.
    public async Task<(CandidateQrIssueStatus Status, CandidateQrResult? Qr)> RegenerateQrAsync(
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

        var token = RefreshTokenFactory.CreatePlainToken();
        var replaced = await _candidates.ReplaceCheckInCodeAsync(
            employerUserId,
            context.StudentUserId,
            context.ShiftId,
            context.ApplicationId,
            RefreshTokenFactory.Hash(token),
            _tokens.Protect(token),
            cancellationToken
        );
        if (!replaced)
        {
            return (CandidateQrIssueStatus.Missing, null);
        }

        return (
            CandidateQrIssueStatus.Ready,
            new CandidateQrResult
            {
                Generated = true,
                Created = true,
                Token = token,
                StudentName = context.FullName,
                ShiftTitle = string.IsNullOrWhiteSpace(context.RoleName) ? "Shift" : context.RoleName,
            }
        );
    }

    // Decrypt the stored ciphertext so View QR can draw the original token.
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
