using EarnMate.Application.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class ApplicationNotifyContextRowConfiguration
    : IEntityTypeConfiguration<ApplicationNotifyContextRow>
{
    public void Configure(EntityTypeBuilder<ApplicationNotifyContextRow> builder)
    {
        builder.HasNoKey();
    }
}
