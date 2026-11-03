using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class CandidateInviteRowConfiguration : IEntityTypeConfiguration<CandidateInviteRow>
{
    public void Configure(EntityTypeBuilder<CandidateInviteRow> builder)
    {
        builder.HasNoKey();
        builder.ToView(null);
    }
}
