using EarnMate.Domain.Entities.Payment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class StudentPaymentAccountConfiguration : IEntityTypeConfiguration<StudentPaymentAccount>
{
    public void Configure(EntityTypeBuilder<StudentPaymentAccount> builder)
    {
        builder.ToTable("StudentPaymentAccount");

        builder.HasKey(row => row.Id);

        builder.Property(row => row.Provider).HasMaxLength(50).IsRequired();
        builder.Property(row => row.ProviderAccountId).HasMaxLength(100).IsRequired();
        builder.Property(row => row.OnboardingReferenceId).HasMaxLength(200);
        builder.Property(row => row.ProviderProductId).HasMaxLength(100);
        builder.Property(row => row.ProviderActivationStatus).HasMaxLength(50);
        builder.Property(row => row.FailureReason).HasMaxLength(500);
        builder.Property(row => row.LastSyncedAt).HasColumnType("datetime2");
        builder.Property(row => row.AccountStatus).IsRequired();
        builder.Property(row => row.IsCurrent).IsRequired();
        builder.Property(row => row.ActivatedAt).HasColumnType("datetime2");
        builder.Property(row => row.DeactivatedAt).HasColumnType("datetime2");
        builder.Property(row => row.CreatedAt).HasColumnType("datetime2").IsRequired();
        builder.Property(row => row.UpdatedAt).HasColumnType("datetime2").IsRequired();
        builder.Property(row => row.RowVersion).IsRowVersion();

        builder.HasIndex(row => row.StudentUserId);
        builder.HasIndex(row => new { row.Provider, row.ProviderAccountId });
        builder
            .HasIndex(row => new { row.Provider, row.OnboardingReferenceId })
            .IsUnique()
            .HasFilter("[OnboardingReferenceId] IS NOT NULL");
        builder
            .HasIndex(row => new { row.StudentUserId, row.Provider })
            .IsUnique()
            .HasFilter("[IsCurrent] = 1");

        builder
            .HasOne(row => row.StudentUser)
            .WithMany()
            .HasForeignKey(row => row.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
