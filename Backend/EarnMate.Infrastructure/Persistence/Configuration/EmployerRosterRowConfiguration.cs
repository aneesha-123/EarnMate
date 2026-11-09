using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class EmployerRosterRowConfiguration : IEntityTypeConfiguration<EmployerRosterRow>
{
    public void Configure(EntityTypeBuilder<EmployerRosterRow> builder)
    {
        builder.HasNoKey();
        builder.ToView(null);
    }
}
