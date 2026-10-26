using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Application.Contracts;
using EarnMate.Domain.Entities.Auth;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories
{
    public class UserRepository : Repository<User>, IUserRepository
    {
        public UserRepository(EarnMateDbContext db)
            : base(db) { }

        public Task<User?> GetByEmailAsync(
            string email,
            CancellationToken cancellationToken = default
        )
        {
            return Set.Include(user => user.Role)
                .FirstOrDefaultAsync(user => user.Email == email, cancellationToken);
        }

        public Task<User?> GetByPhoneAsync(
            string phoneE164,
            CancellationToken cancellationToken = default
        )
        {
            return Set.Include(user => user.Role)
                .FirstOrDefaultAsync(user => user.PhoneE164 == phoneE164, cancellationToken);
        }

        public Task<Role?> GetRolesByModeAsync(
            RoleModeEnum mode,
            CancellationToken cancellationToken = default
        )
        {
            return Db.Roles.FirstOrDefaultAsync(role => role.Mode == mode, cancellationToken);
        }
    }
}
