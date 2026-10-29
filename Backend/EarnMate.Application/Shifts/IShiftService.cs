using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Shifts;

public interface IShiftService
{
    Task<SaveShiftResult> SaveDraftAsync(
        int employerUserId,
        SaveShiftRequest request,
        CancellationToken cancellationToken = default
    );
    Task<ShiftResponse?> GetAsync(
        int employerUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    );
    Task<SaveShiftResult> PublishAsync(
        int employerUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    );
}
