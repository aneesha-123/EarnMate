using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Domain.Entities.Auth;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Persistence
{
    public class EarnMateDbContext:DbContext
    {
        public EarnMateDbContext(DbContextOptions<EarnMateDbContext> options):base(options)
        {

        }

        public DbSet<User> Users => Set<User>();
        public DbSet<Role> Roles => Set<Role>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(EarnMateDbContext).Assembly);
        }
    }
}
