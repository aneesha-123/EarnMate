using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Application.Contracts;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories
{
    public class Repository<T> : IRepository<T>
        where T : class
    {
        protected readonly EarnMateDbContext Db;
        protected readonly DbSet<T> Set;

        public Repository(EarnMateDbContext db)
        {
            Db = db;
            Set = db.Set<T>(); //Db.User.Where
        }

        public virtual Task<T> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return Set.FindAsync(new object[] { id }, cancellationToken).AsTask();
        }

        public virtual async Task AddAsync(
            T entity,
            CancellationToken cancellationToken = default
        ) => await Set.AddAsync(entity, cancellationToken);

        public virtual Task UpdateAsync(T entity, CancellationToken cancellationToken = default)
        {
            Set.Update(entity);
            return Task.CompletedTask;
        }

        public virtual Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Db.SaveChangesAsync(cancellationToken);
    }
}
