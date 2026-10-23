using EarnMate.Domain.Entities.Employer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class HubConfiguration : IEntityTypeConfiguration<Hubs>
{
    public void Configure(EntityTypeBuilder<Hubs> builder)
    {
        builder.ToTable("Hubs");
        builder.HasKey(hub => hub.Id);

        builder.Property(hub => hub.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.HasIndex(hub => hub.Name)
            .IsUnique();

        builder.HasData(
            new Hubs { Id = 1, Name = "Kathmandu" },
            new Hubs { Id = 2, Name = "Lalitpur" },
            new Hubs { Id = 3, Name = "Bhaktapur" },
            new Hubs { Id = 4, Name = "Kirtipur" }
        );
    }
}
