using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class CandidateUpdateRowConfiguration : IEntityTypeConfiguration<CandidateUpdateRow>
{
    public void Configure(EntityTypeBuilder<CandidateUpdateRow> builder)
    {
        builder.HasNoKey();
        builder.ToView(null);
    }
}
