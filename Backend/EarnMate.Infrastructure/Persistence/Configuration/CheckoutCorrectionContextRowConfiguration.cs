using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class CheckoutCorrectionContextRowConfiguration
    : IEntityTypeConfiguration<CheckoutCorrectionContextRow>
{
    public void Configure(EntityTypeBuilder<CheckoutCorrectionContextRow> builder)
    {
        builder.HasNoKey();
        builder.ToView(null);
    }
}
