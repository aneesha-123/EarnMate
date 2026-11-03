using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class CandidateHireRowConfiguration : IEntityTypeConfiguration<CandidateHireRow>
{
    public void Configure(EntityTypeBuilder<CandidateHireRow> builder)
    {
        builder.HasNoKey();
        builder.ToView(null);
    }
}
