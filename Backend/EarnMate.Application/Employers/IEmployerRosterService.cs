using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Employers;

public interface IEmployerRosterService
{
    Task<EmployerRosterResult> GetWeeklyRosterAsync(
        int employerUserId,
        DateTime? weekStart,
        CancellationToken cancellationToken = default
    );

    // Employer camera scan. Same QR does check-in first, then check-out.
    Task<(CheckInScanStatus Status, CheckInScanResult? Result)> CheckInFromQrAsync(
        int employerUserId,
        string? token,
        CancellationToken cancellationToken = default
    );

    // Employer approves a missing check-out after the scan window closed.
    Task<(CheckoutCorrectionStatus Status, CheckoutCorrectionResult? Result)> CorrectCheckoutAsync(
        int employerUserId,
        int applicationId,
        DateTime? checkedOutAt,
        CancellationToken cancellationToken = default
    );
}
