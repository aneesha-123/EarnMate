using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Shifts;

public class ShiftListService : IShiftListService
{
    private readonly IShiftListRepository _shifts;

    public ShiftListService(IShiftListRepository shifts)
    {
        _shifts = shifts;
    }

    public Task<ShiftListResult> ListAsync(
        ShiftListQuery query,
        CancellationToken cancellationToken = default
    )
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 50 ? 5 : query.PageSize;
        return _shifts.ListPublishedAsync(
            new ShiftListQuery
            {
                Keyword = string.IsNullOrWhiteSpace(query.Keyword) ? null : query.Keyword.Trim(),
                HubId = query.HubId,
                BusinessCategoryId = query.BusinessCategoryId,
                MinRate = query.MinRate,
                MaxRate = query.MaxRate,
                Window = string.IsNullOrWhiteSpace(query.Window) ? null : query.Window.Trim(),
                Page = page,
                PageSize = pageSize,
                StudentUserId = query.StudentUserId,
            },
            cancellationToken
        );
    }
}
