using EarnMate.Domain.Entities.Auth;
using EarnMate.Domain.Entities.Employer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class EmployerProfileConfiguration : IEntityTypeConfiguration<EmployerProfile>
{
    public void Configure(EntityTypeBuilder<EmployerProfile> builder)
    {
        builder.ToTable("EmployerProfile");
        builder.HasKey(profile => profile.UserId);

        builder.Property(profile => profile.BusinessName)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(profile => profile.OwnerName)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(profile => profile.PanNumber)
            .IsRequired()
            .HasMaxLength(9);

        builder.HasIndex(profile => profile.PanNumber)
            .IsUnique();

        builder.HasOne<User>()
            .WithOne()
            .HasForeignKey<EmployerProfile>(profile => profile.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<BusinessCategories>()
            .WithMany()
            .HasForeignKey(profile => profile.BusinessCategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Hubs>()
            .WithMany()
            .HasForeignKey(profile => profile.HubId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
