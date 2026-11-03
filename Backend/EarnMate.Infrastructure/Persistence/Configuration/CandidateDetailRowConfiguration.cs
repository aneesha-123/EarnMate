using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class CandidateDetailRowConfiguration : IEntityTypeConfiguration<CandidateDetailRow>
{
    public void Configure(EntityTypeBuilder<CandidateDetailRow> builder)
    {
        builder.HasNoKey();
        builder.ToView(null);
    }
}
