using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Domain.Entities.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration
{
    public class RoleConfiguration : IEntityTypeConfiguration<Role>
    {
        public void Configure(EntityTypeBuilder<Role> builder)
        {
            builder.ToTable("Roles");

            builder.HasKey(role => role.Id);

            builder.Property(role => role.Name).IsRequired().HasMaxLength(50);

            builder.Property(role => role.Mode).HasConversion<string>().HasMaxLength(20);

            builder.HasIndex(role => role.Mode).IsUnique();

            builder.HasData(
                new Role
                {
                    Id = 1,
                    Name = "Student",
                    Mode = RoleModeEnum.Student,
                },
                new Role
                {
                    Id = 2,
                    Name = "Employer",
                    Mode = RoleModeEnum.Employer,
                },
                new Role
                {
                    Id = 3,
                    Name = "Admin",
                    Mode = RoleModeEnum.Admin,
                }
            );
        }
    }
}
