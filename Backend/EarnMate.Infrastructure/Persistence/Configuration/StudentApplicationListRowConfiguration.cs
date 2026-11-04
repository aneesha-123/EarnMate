using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class StudentApplicationListRowConfiguration
    : IEntityTypeConfiguration<StudentApplicationListRow>
{
    public void Configure(EntityTypeBuilder<StudentApplicationListRow> builder)
    {
        builder.HasNoKey();
        builder.ToView(null);
    }
}
