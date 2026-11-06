using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class CandidateQrContextRowConfiguration : IEntityTypeConfiguration<CandidateQrContextRow>
{
    public void Configure(EntityTypeBuilder<CandidateQrContextRow> builder)
    {
        builder.HasNoKey();
        builder.ToView(null);
    }
}
