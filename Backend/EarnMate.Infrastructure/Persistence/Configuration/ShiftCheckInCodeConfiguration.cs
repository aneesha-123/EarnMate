using EarnMate.Domain.Entities.Auth;
using EarnMate.Domain.Entities.Shift;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class ShiftCheckInCodeConfiguration : IEntityTypeConfiguration<ShiftCheckInCode>
{
    public void Configure(EntityTypeBuilder<ShiftCheckInCode> builder)
    {
        builder.ToTable("ShiftCheckInCode");
        builder.HasKey(code => code.Id);

        builder.Property(code => code.TokenHash).HasMaxLength(64).IsRequired();
        builder.Property(code => code.ProtectedToken).IsRequired();
        builder.Property(code => code.CreatedAt).IsRequired();

        builder.HasIndex(code => code.TokenHash).IsUnique();
        builder.HasIndex(code => code.ApplicationId).IsUnique();
        builder.HasIndex(code => new { code.EmployerUserId, code.ShiftId, code.StudentUserId }).IsUnique();

        builder
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(code => code.EmployerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(code => code.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<Shift>()
            .WithMany()
            .HasForeignKey(code => code.ShiftId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
