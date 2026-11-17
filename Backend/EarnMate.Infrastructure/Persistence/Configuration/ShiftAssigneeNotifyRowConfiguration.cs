using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class ShiftAssigneeNotifyRowConfiguration : IEntityTypeConfiguration<ShiftAssigneeNotifyRow>
{
    public void Configure(EntityTypeBuilder<ShiftAssigneeNotifyRow> builder)
    {
        // Keyless FromSqlInterpolated projection — not a physical table.
        builder.HasNoKey();
        builder.ToView(null);
    }
}
