using EarnMate.Domain.Entities.Payment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class TransferConfiguration : IEntityTypeConfiguration<Transfer>
{
    public void Configure(EntityTypeBuilder<Transfer> builder)
    {
        builder.ToTable(
            "Transfer",
            table =>
            {
                table.HasCheckConstraint("CK_Transfer_Amount_Positive", "[Amount] > 0");
                table.HasCheckConstraint(
                    "CK_Transfer_AttemptNumber_Positive",
                    "[AttemptNumber] > 0"
                );
            }
        );

        builder.HasKey(row => row.Id);

        builder.Property(row => row.Provider).HasMaxLength(50).IsRequired();
        builder.Property(row => row.ProviderTransferId).HasMaxLength(100);
        builder.Property(row => row.IdempotencyKey).HasMaxLength(100).IsRequired();
        builder.Property(row => row.Amount).HasColumnType("decimal(18,2)").IsRequired();
        builder.Property(row => row.Currency).HasMaxLength(3).IsRequired().HasDefaultValue("INR");
        builder.Property(row => row.TransferStatus).IsRequired();
        builder.Property(row => row.SettlementStatus).IsRequired();
        builder.Property(row => row.FailureCode).HasMaxLength(100);
        builder.Property(row => row.FailureReason).HasMaxLength(1000);
        builder.Property(row => row.CreatedAt).HasColumnType("datetime2").IsRequired();
        builder.Property(row => row.UpdatedAt).HasColumnType("datetime2").IsRequired();
        builder.Property(row => row.InitiatedAt).HasColumnType("datetime2");
        builder.Property(row => row.SettledAt).HasColumnType("datetime2");
        builder.Property(row => row.RowVersion).IsRowVersion();

        builder.HasIndex(row => new { row.PaymentId, row.AttemptNumber }).IsUnique();
        builder.HasIndex(row => row.IdempotencyKey).IsUnique();
        builder
            .HasIndex(row => new { row.Provider, row.ProviderTransferId })
            .IsUnique()
            .HasFilter("[ProviderTransferId] IS NOT NULL");
        builder.HasIndex(row => row.StudentPaymentAccountId);
        builder.HasIndex(row => row.TransferStatus);
        builder.HasIndex(row => row.SettlementStatus);

        builder
            .HasOne(row => row.Payment)
            .WithMany(payment => payment.Transfers)
            .HasForeignKey(row => row.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(row => row.StudentPaymentAccount)
            .WithMany()
            .HasForeignKey(row => row.StudentPaymentAccountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
