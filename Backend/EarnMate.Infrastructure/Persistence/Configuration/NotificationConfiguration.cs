using EarnMate.Domain.Entities.Auth;
using EarnMate.Domain.Entities.Notification;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notification");
        builder.HasKey(row => row.Id);

        builder.Property(row => row.Title).HasMaxLength(200).IsRequired();
        builder.Property(row => row.Message).HasMaxLength(1000).IsRequired();
        builder.Property(row => row.Type).HasMaxLength(100).IsRequired();
        builder.Property(row => row.ReferenceType).HasMaxLength(100);
        builder.Property(row => row.IsRead).HasDefaultValue(false);
        builder.Property(row => row.CreatedAt).IsRequired();

        builder
            .HasOne(row => row.User)
            .WithMany()
            .HasForeignKey(row => row.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(row => row.UserId);
        builder.HasIndex(row => row.CreatedAt);
        builder.HasIndex(row => new { row.UserId, row.IsRead, row.CreatedAt });
    }
}
