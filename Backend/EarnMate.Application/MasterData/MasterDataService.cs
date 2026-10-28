using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.MasterData;

public class MasterDataService : IMasterDataService
{
    private readonly IMasterDataRepository _masterData;

    public MasterDataService(IMasterDataRepository masterData)
    {
        _masterData = masterData;
    }

    public Task<IReadOnlyList<LookupItem>> GetCollegesAsync(
        CancellationToken cancellationToken = default
    )
    {
        return _masterData.GetCollegesAsync(cancellationToken);
    }

    public Task<IReadOnlyList<LookupItem>> GetCoursesAsync(
        CancellationToken cancellationToken = default
    )
    {
        return _masterData.GetCoursesAsync(cancellationToken);
    }

    public Task<IReadOnlyList<LookupItem>> GetSemestersAsync(
        CancellationToken cancellationToken = default
    )
    {
        return _masterData.GetSemestersAsync(cancellationToken);
    }

    public Task<IReadOnlyList<LookupItem>> GetBusinessCategoriesAsync(
        CancellationToken cancellationToken = default
    )
    {
        return _masterData.GetBusinessCategoriesAsync(cancellationToken);
    }

    public Task<IReadOnlyList<LookupItem>> GetHubsAsync(
        CancellationToken cancellationToken = default
    )
    {
        return _masterData.GetHubsAsync(cancellationToken);
    }
}
