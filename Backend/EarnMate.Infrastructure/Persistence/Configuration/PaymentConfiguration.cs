using EarnMate.Domain.Entities.Auth;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Domain.Entities.Shift;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable(
            "Payment",
            table =>
            {
                table.HasCheckConstraint("CK_Payment_Amount_Positive", "[Amount] > 0");
                table.HasCheckConstraint("CK_Payment_SlotNumber_Positive", "[SlotNumber] > 0");
            }
        );

        builder.HasKey(row => row.Id);

        builder.Property(row => row.Amount).HasColumnType("decimal(18,2)").IsRequired();
        builder.Property(row => row.Currency).HasMaxLength(3).IsRequired().HasDefaultValue("INR");
        builder.Property(row => row.Provider).HasMaxLength(50).IsRequired();
        builder.Property(row => row.Status).IsRequired();
        builder.Property(row => row.CreatedAt).HasColumnType("datetime2").IsRequired();
        builder.Property(row => row.UpdatedAt).HasColumnType("datetime2").IsRequired();
        builder.Property(row => row.PaidAt).HasColumnType("datetime2");
        builder.Property(row => row.RowVersion).IsRowVersion();

        // ApplicationId is scalar only — dbo.ShiftApplication is not an EF-mapped Domain entity.
        builder.Property(row => row.ApplicationId);

        builder.HasIndex(row => new { row.ShiftId, row.SlotNumber }).IsUnique();
        builder.HasIndex(row => row.ShiftId);
        builder.HasIndex(row => row.EmployerUserId);
        builder.HasIndex(row => row.StudentUserId);
        builder.HasIndex(row => row.Status);
        builder.HasIndex(row => row.ApplicationId);

        builder
            .HasOne(row => row.Shift)
            .WithMany()
            .HasForeignKey(row => row.ShiftId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(row => row.EmployerUser)
            .WithMany()
            .HasForeignKey(row => row.EmployerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(row => row.StudentUser)
            .WithMany()
            .HasForeignKey(row => row.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
