using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Shift;

namespace EarnMate.Application.Contracts;

public interface IShiftRepository : IRepository<Shift>
{
    Task<bool> EmployerExistsAsync(
        int employerUserId,
        CancellationToken cancellationToken = default
    );
    Task<bool> ShiftRoleExistsAsync(int roleId, CancellationToken cancellationToken = default);
    Task<bool> HourlyRateExistsAsync(int rateId, CancellationToken cancellationToken = default);
    Task<bool> SkillsExistAsync(
        IReadOnlyCollection<int> skillIds,
        CancellationToken cancellationToken = default
    );
    Task<Shift?> FindForEmployerAsync(
        int shiftId,
        int employerUserId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Loads the employer-owned shift under UPDLOCK, ROWLOCK for publish/funding gates.
    /// Must run inside an ambient database transaction.
    /// </summary>
    Task<Shift?> FindForEmployerForUpdateAsync(
        int shiftId,
        int employerUserId,
        CancellationToken cancellationToken = default
    );
    Task<int> GetHourlyRateAmountAsync(int rateId, CancellationToken cancellationToken = default);
    Task<ShiftResponse?> GetForEmployerAsync(
        int shiftId,
        int employerUserId,
        CancellationToken cancellationToken = default
    );
    Task<IReadOnlyList<EmployerShiftSummary>> ListForEmployerAsync(
        int employerUserId,
        CancellationToken cancellationToken = default
    );
    Task ReplaceSkillsAsync(
        int shiftId,
        IReadOnlyCollection<int> skillIds,
        CancellationToken cancellationToken = default
    );

    Task<int?> GetEmployerUserIdByShiftIdAsync(
        int shiftId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Students with an active offer or hire on the shift (for schedule-change notices).
    /// </summary>
    Task<IReadOnlyList<ShiftAssigneeNotifyRow>> ListAssignedStudentRecipientsAsync(
        int shiftId,
        CancellationToken cancellationToken = default
    );
}
