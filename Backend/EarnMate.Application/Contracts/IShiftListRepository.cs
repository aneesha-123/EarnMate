using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Contracts;

public interface IShiftListRepository
{
    Task<ShiftListResult> ListPublishedAsync(
        ShiftListQuery query,
        CancellationToken cancellationToken = default
    );
}
