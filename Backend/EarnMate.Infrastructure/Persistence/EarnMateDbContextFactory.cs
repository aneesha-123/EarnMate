using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EarnMate.Infrastructure.Persistence;

/// <summary>
/// Design-time factory so EF migrations can be generated without starting EarnMate.Api.
/// Does not connect to a database when scaffolding migrations.
/// </summary>
public sealed class EarnMateDbContextFactory : IDesignTimeDbContextFactory<EarnMateDbContext>
{
    public EarnMateDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<EarnMateDbContext>()
            .UseSqlServer(
                "Server=(localdb)\\mssqllocaldb;Database=EarnMate_DesignTime;Trusted_Connection=True;TrustServerCertificate=True"
            )
            .Options;

        return new EarnMateDbContext(options);
    }
}
