using EarnMate.Domain.Entities.Payment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class PaymentWebhookEventConfiguration : IEntityTypeConfiguration<PaymentWebhookEvent>
{
    public void Configure(EntityTypeBuilder<PaymentWebhookEvent> builder)
    {
        builder.ToTable(
            "PaymentWebhookEvent",
            table =>
            {
                table.HasCheckConstraint(
                    "CK_PaymentWebhookEvent_ProcessingAttempts_NonNegative",
                    "[ProcessingAttempts] >= 0"
                );
            }
        );

        builder.HasKey(row => row.Id);

        builder.Property(row => row.Provider).HasMaxLength(50).IsRequired();
        builder.Property(row => row.ProviderEventId).HasMaxLength(150).IsRequired();
        builder.Property(row => row.EventType).HasMaxLength(150).IsRequired();
        builder.Property(row => row.ProcessingStatus).IsRequired();
        builder.Property(row => row.SignatureVerified).IsRequired();
        builder.Property(row => row.PayloadMinimized).HasMaxLength(4000);
        builder.Property(row => row.ReceivedAt).HasColumnType("datetime2").IsRequired();
        builder.Property(row => row.ProcessedAt).HasColumnType("datetime2");
        builder.Property(row => row.ProcessingStartedAt).HasColumnType("datetime2");
        builder.Property(row => row.LockedUntil).HasColumnType("datetime2");
        builder.Property(row => row.ClaimToken).HasColumnType("uniqueidentifier");
        builder.Property(row => row.FailureReason).HasMaxLength(1000);
        builder.Property(row => row.ProcessingAttempts).IsRequired().HasDefaultValue(0);

        builder.HasIndex(row => new { row.Provider, row.ProviderEventId }).IsUnique();
        builder.HasIndex(row => row.RelatedPaymentId);
        builder.HasIndex(row => row.ProcessingStatus);
        builder.HasIndex(row => row.ReceivedAt);
        builder
            .HasIndex(row => new { row.ProcessingStatus, row.LockedUntil })
            .HasDatabaseName("IX_PaymentWebhookEvent_Status_LockedUntil");

        builder
            .HasOne(row => row.RelatedPayment)
            .WithMany()
            .HasForeignKey(row => row.RelatedPaymentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
