using EarnMate.Domain.Entities.Auth;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EarnMate.Application.Contracts
{
    public interface IUserRepository
    {
        Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
        Task<User?> GetByPhoneAsync(string phoneE164, CancellationToken cancellationToken = default);
        Task<Role?> GetRolesByModeAsync(RoleModeEnum mode, CancellationToken cancellationToken = default);

        Task AddAsync(User user, CancellationToken cancellationToken = default);

        Task SaveChangesAsync(CancellationToken cancellation = default);

    }
}
