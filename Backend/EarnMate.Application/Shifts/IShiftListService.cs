using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Shifts;

public interface IShiftListService
{
    Task<ShiftListResult> ListAsync(
        ShiftListQuery query,
        CancellationToken cancellationToken = default
    );
}
