using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Contracts
{
    public interface IMasterDataRepository
    {
        Task<IReadOnlyList<LookupItem>> GetCollegesAsync(
            CancellationToken cancellationToken = default
        );
        Task<IReadOnlyList<LookupItem>> GetCoursesAsync(
            CancellationToken cancellationToken = default
        );
        Task<IReadOnlyList<LookupItem>> GetSemestersAsync(
            CancellationToken cancellationToken = default
        );
        Task<IReadOnlyList<LookupItem>> GetBusinessCategoriesAsync(
            CancellationToken cancellationToken = default
        );
        Task<IReadOnlyList<LookupItem>> GetHubsAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<LookupItem>> GetShiftRolesAsync(
            CancellationToken cancellationToken = default
        );
        Task<IReadOnlyList<LookupItem>> GetSkillsAsync(
            CancellationToken cancellationToken = default
        );
        Task<IReadOnlyList<HourlyRateItem>> GetHourlyRatesAsync(
            CancellationToken cancellationToken = default
        );
    }
}
