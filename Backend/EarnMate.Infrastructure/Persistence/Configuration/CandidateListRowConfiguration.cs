using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class CandidateListRowConfiguration : IEntityTypeConfiguration<CandidateListRow>
{
    public void Configure(EntityTypeBuilder<CandidateListRow> builder)
    {
        builder.HasNoKey();
        builder.ToView(null);
    }
}
