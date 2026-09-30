using EarnMate.Application.Contracts;
using EarnMate.Domain.Entities.Auth;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EarnMate.Infrastructure.Repositories
{
    public class UserRepository :IUserRepository
    {
        private readonly EarnMateDbContext _db;
        public UserRepository(EarnMateDbContext db)
        {
            _db = db;
        }

        public Task<User?> GetByEmailAsync (string email,CancellationToken cancellationToken=default)
        {
            return _db.Users.FirstOrDefaultAsync(user => user.Email == email, cancellationToken);
        }

        public Task<User?> GetByPhoneAsync(string phoneE164, CancellationToken cancellationToken=default)
        {
            return _db.Users.FirstOrDefaultAsync(user => user.PhoneE164 == phoneE164, cancellationToken);
        }

        public Task<Role?> GetRolesByModeAsync(RoleModeEnum mode,CancellationToken cancellationToken=default)
        {
            return _db.Roles.FirstOrDefaultAsync(role => role.Mode == mode, cancellationToken);
        }

        public async Task AddAsync(User user , CancellationToken cancellationToken= default)
        {
            await _db.Users.AddAsync(user, cancellationToken);
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken=default)
        {
            return _db.SaveChangesAsync(cancellationToken);
        }
    }
}
