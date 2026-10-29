using EarnMate.Domain.Entities.Auth;
using EarnMate.Domain.Entities.Shift;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class ShiftConfiguration : IEntityTypeConfiguration<Shift>
{
    public void Configure(EntityTypeBuilder<Shift> builder)
    {
        builder.ToTable("Shift");
        builder.HasKey(shift => shift.Id);

        builder.Property(shift => shift.CustomRoleName).HasMaxLength(200);
        builder.Property(shift => shift.FloorStation).IsRequired().HasMaxLength(200);
        builder.Property(shift => shift.RadiusKm).HasColumnType("decimal(5,1)");
        builder.Property(shift => shift.EscrowAmount).HasColumnType("decimal(18,2)");
        builder.Property(shift => shift.Status).IsRequired();
        builder.Property(shift => shift.CreatedAt).IsRequired();

        builder.HasIndex(shift => shift.EmployerUserId);

        builder
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(shift => shift.EmployerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<ShiftRoles>()
            .WithMany()
            .HasForeignKey(shift => shift.ShiftRoleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<HourlyRates>()
            .WithMany()
            .HasForeignKey(shift => shift.HourlyRateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
