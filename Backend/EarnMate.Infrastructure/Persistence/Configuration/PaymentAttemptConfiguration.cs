using EarnMate.Domain.Entities.Payment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class PaymentAttemptConfiguration : IEntityTypeConfiguration<PaymentAttempt>
{
    public void Configure(EntityTypeBuilder<PaymentAttempt> builder)
    {
        builder.ToTable(
            "PaymentAttempt",
            table =>
            {
                table.HasCheckConstraint(
                    "CK_PaymentAttempt_AttemptNumber_Positive",
                    "[AttemptNumber] > 0"
                );
            }
        );

        builder.HasKey(row => row.Id);

        builder.Property(row => row.Provider).HasMaxLength(50).IsRequired();
        builder.Property(row => row.ProviderOrderId).HasMaxLength(100);
        builder.Property(row => row.ProviderPaymentId).HasMaxLength(100);
        builder.Property(row => row.IdempotencyKey).HasMaxLength(100).IsRequired();
        builder.Property(row => row.Status).IsRequired();
        builder.Property(row => row.FailureCode).HasMaxLength(100);
        builder.Property(row => row.FailureReason).HasMaxLength(1000);
        builder.Property(row => row.CreatedAt).HasColumnType("datetime2").IsRequired();
        builder.Property(row => row.UpdatedAt).HasColumnType("datetime2").IsRequired();
        builder.Property(row => row.RowVersion).IsRowVersion();

        builder.HasIndex(row => new { row.PaymentId, row.AttemptNumber }).IsUnique();
        builder.HasIndex(row => row.IdempotencyKey).IsUnique();
        builder.HasIndex(row => row.ProviderOrderId);
        builder
            .HasIndex(row => new { row.Provider, row.ProviderPaymentId })
            .IsUnique()
            .HasFilter("[ProviderPaymentId] IS NOT NULL");
        builder.HasIndex(row => row.Status);

        builder
            .HasOne(row => row.Payment)
            .WithMany(payment => payment.Attempts)
            .HasForeignKey(row => row.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
