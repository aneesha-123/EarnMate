using EarnMate.Domain.Entities.Shift;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class ShiftRoleConfiguration : IEntityTypeConfiguration<ShiftRoles>
{
    public void Configure(EntityTypeBuilder<ShiftRoles> builder)
    {
        builder.ToTable("ShiftRoles");
        builder.HasKey(role => role.Id);
        builder.Property(role => role.Name).IsRequired().HasMaxLength(200);
        builder.HasIndex(role => role.Name).IsUnique();

        builder.HasData(
            new ShiftRoles { Id = 1, Name = "Barista & Floor Support" },
            new ShiftRoles { Id = 2, Name = "Cashier & POS Billing" },
            new ShiftRoles { Id = 3, Name = "Kitchen / Prep Assistant" },
            new ShiftRoles { Id = 4, Name = "Weekend Rush Support" },
            new ShiftRoles { Id = 5, Name = "Inventory & Stocking" }
        );
    }
}
