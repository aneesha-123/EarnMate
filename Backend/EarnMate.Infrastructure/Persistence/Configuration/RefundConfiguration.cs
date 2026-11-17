using EarnMate.Domain.Entities.Payment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable(
            "Refund",
            table =>
            {
                table.HasCheckConstraint("CK_Refund_Amount_Positive", "[Amount] > 0");
            }
        );

        builder.HasKey(row => row.Id);

        builder.Property(row => row.Provider).HasMaxLength(50).IsRequired();
        builder.Property(row => row.ProviderRefundId).HasMaxLength(100);
        builder.Property(row => row.IdempotencyKey).HasMaxLength(100).IsRequired();
        builder.Property(row => row.Amount).HasColumnType("decimal(18,2)").IsRequired();
        builder.Property(row => row.Currency).HasMaxLength(3).IsRequired().HasDefaultValue("INR");
        builder.Property(row => row.Status).IsRequired();
        builder.Property(row => row.Reason).HasMaxLength(500);
        builder.Property(row => row.CreatedAt).HasColumnType("datetime2").IsRequired();
        builder.Property(row => row.UpdatedAt).HasColumnType("datetime2").IsRequired();
        builder.Property(row => row.ProcessedAt).HasColumnType("datetime2");
        builder.Property(row => row.RowVersion).IsRowVersion();

        builder.HasIndex(row => row.PaymentId);
        builder.HasIndex(row => row.IdempotencyKey).IsUnique();
        builder
            .HasIndex(row => new { row.Provider, row.ProviderRefundId })
            .IsUnique()
            .HasFilter("[ProviderRefundId] IS NOT NULL");
        builder.HasIndex(row => row.Status);

        builder
            .HasOne(row => row.Payment)
            .WithMany(payment => payment.Refunds)
            .HasForeignKey(row => row.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
