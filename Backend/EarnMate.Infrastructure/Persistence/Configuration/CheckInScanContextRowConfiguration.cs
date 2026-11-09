using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class CheckInScanContextRowConfiguration : IEntityTypeConfiguration<CheckInScanContextRow>
{
    public void Configure(EntityTypeBuilder<CheckInScanContextRow> builder)
    {
        builder.HasNoKey();
        builder.ToView(null);
    }
}
