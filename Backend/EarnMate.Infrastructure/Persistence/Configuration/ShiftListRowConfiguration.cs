using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class ShiftListRowConfiguration : IEntityTypeConfiguration<ShiftListRow>
{
    public void Configure(EntityTypeBuilder<ShiftListRow> builder)
    {
        builder.HasNoKey();
        builder.ToView(null);
    }
}
