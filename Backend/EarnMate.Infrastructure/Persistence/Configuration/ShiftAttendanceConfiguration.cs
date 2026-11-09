using EarnMate.Domain.Entities.Auth;
using EarnMate.Domain.Entities.Shift;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class ShiftAttendanceConfiguration : IEntityTypeConfiguration<ShiftAttendance>
{
    public void Configure(EntityTypeBuilder<ShiftAttendance> builder)
    {
        builder.ToTable("ShiftAttendance");
        builder.HasKey(row => row.Id);

        builder.Property(row => row.CreatedAt).IsRequired();

        builder.HasIndex(row => row.ApplicationId).IsUnique();
        builder.HasIndex(row => new { row.EmployerUserId, row.ShiftId, row.StudentUserId }).IsUnique();

        builder
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(row => row.EmployerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(row => row.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<Shift>()
            .WithMany()
            .HasForeignKey(row => row.ShiftId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
