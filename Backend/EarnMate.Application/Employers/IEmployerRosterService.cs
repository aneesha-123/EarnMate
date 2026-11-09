using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Employers;

public interface IEmployerRosterService
{
    Task<EmployerRosterResult> GetWeeklyRosterAsync(
        int employerUserId,
        DateTime? weekStart,
        CancellationToken cancellationToken = default
    );

    // Employer camera scan. Token is the QR payload; never trust ids from the client.
    Task<(CheckInScanStatus Status, CheckInScanResult? Result)> CheckInFromQrAsync(
        int employerUserId,
        string? token,
        CancellationToken cancellationToken = default
    );
}
