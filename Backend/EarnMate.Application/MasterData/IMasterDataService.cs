using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.MasterData;

public interface IMasterDataService
{
    Task<IReadOnlyList<LookupItem>> GetCollegesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LookupItem>> GetCoursesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LookupItem>> GetSemestersAsync(
        CancellationToken cancellationToken = default
    );
    Task<IReadOnlyList<LookupItem>> GetBusinessCategoriesAsync(
        CancellationToken cancellationToken = default
    );
    Task<IReadOnlyList<LookupItem>> GetHubsAsync(CancellationToken cancellationToken = default);
}
