using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Domain.Entities.Auth;

namespace EarnMate.Application.Contracts
{
    public interface IUserRepository : IRepository<User>
    {
        Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
        Task<User?> GetByPhoneAsync(
            string phoneE164,
            CancellationToken cancellationToken = default
        );
        Task<Role?> GetRolesByModeAsync(
            RoleModeEnum mode,
            CancellationToken cancellationToken = default
        );
    }
}
