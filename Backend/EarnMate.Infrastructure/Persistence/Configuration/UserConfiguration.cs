using EarnMate.Domain.Entities.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EarnMate.Infrastructure.Persistence.Configuration
{
    public class UserConfiguration:IEntityTypeConfiguration<User>
    {

        public void Configure(EntityTypeBuilder<User> builder)
        {
            builder.ToTable("Users");
            builder.HasKey(user => user.Id);

            builder.Property(u => u.Email)
                .HasMaxLength(255);
    
            builder.Property(u => u.PhoneE164)
                .HasMaxLength(20);

            builder.Property(u => u.PasswordHash)
                .IsRequired()
                .HasMaxLength(225);

            builder.Property(u=>u.IsActive)
                .HasDefaultValue(true);

            builder.Property(u => u.CreatedAt)
                .HasDefaultValueSql("GETDATE()");
            builder.Property(u => u.UpdatedAt)
                .HasDefaultValueSql("GETDATE()");

            builder.HasIndex(u => u.Email)
                .IsUnique()
                .HasFilter("[Email] IS NOT NULL");
            // Apply the unique index only to rows where Email has a value.

            builder.HasIndex(u => u.PhoneE164)
                .IsUnique()
                .HasFilter("[PhoneE164] IS NOT NULL");
            // Apply the unique index only to rows where PhoneE164 has a value.


            //Relationship
            builder.HasOne(u=>u.Role)
                .WithMany(role => role.Users)
                .HasForeignKey(u=>u.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
            //Don't allow a Role to be deleted if Users are still using that Role.

        }
    }
}
