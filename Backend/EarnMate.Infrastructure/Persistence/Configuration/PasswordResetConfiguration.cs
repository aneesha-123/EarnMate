using EarnMate.Domain.Entities.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class PasswordResetConfiguration : IEntityTypeConfiguration<PasswordReset>
{
    public void Configure(EntityTypeBuilder<PasswordReset> builder)
    {
        builder.ToTable("PasswordReset");
        builder.HasKey(reset => reset.Id);

        builder.Property(reset => reset.CodeHash).HasMaxLength(64).IsRequired();
        builder.Property(reset => reset.ResetTokenHash).HasMaxLength(64);
        builder.Property(reset => reset.CreateAt).IsRequired();
        builder.Property(reset => reset.ExpiresAt).IsRequired();

        builder
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(reset => reset.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(reset => reset.UserId);
        builder.HasIndex(reset => reset.ResetTokenHash);
    }
}
