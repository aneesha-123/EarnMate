using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Contracts;

public interface IEmployerRosterRepository
{
    Task<IReadOnlyList<EmployerRosterRow>> ListHiredForWeekAsync(
        int employerUserId,
        DateTime weekStartUtc,
        DateTime weekEndUtc,
        CancellationToken cancellationToken = default
    );

    // Token hash must belong to this employer. Null when the QR is unknown or foreign.
    Task<CheckInScanContextRow?> GetScanContextByTokenHashAsync(
        int employerUserId,
        string tokenHash,
        CancellationToken cancellationToken = default
    );

    Task<CheckoutCorrectionContextRow?> GetCorrectionContextAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );

    // Creates or updates attendance with CheckedInAt. Returns false if an active check-in already exists.
    Task<bool> RecordCheckInAsync(
        int employerUserId,
        int studentUserId,
        int shiftId,
        int applicationId,
        DateTime checkedInAtUtc,
        CancellationToken cancellationToken = default
    );

    // Sets CheckedOutAt on the active attendance row. Returns false if missing check-in or already checked out.
    Task<bool> RecordCheckOutAsync(
        int employerUserId,
        int applicationId,
        DateTime checkedOutAt,
        CancellationToken cancellationToken = default
    );
}
