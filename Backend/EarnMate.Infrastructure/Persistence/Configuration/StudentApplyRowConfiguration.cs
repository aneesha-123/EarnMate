using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class StudentApplyRowConfiguration : IEntityTypeConfiguration<StudentApplyRow>
{
    public void Configure(EntityTypeBuilder<StudentApplyRow> builder)
    {
        builder.HasNoKey();
        builder.ToView(null);
    }
}
