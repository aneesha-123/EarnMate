using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class OfferAcceptRowConfiguration : IEntityTypeConfiguration<OfferAcceptRow>
{
    public void Configure(EntityTypeBuilder<OfferAcceptRow> builder)
    {
        builder.HasNoKey();
        builder.ToView(null);
    }
}
