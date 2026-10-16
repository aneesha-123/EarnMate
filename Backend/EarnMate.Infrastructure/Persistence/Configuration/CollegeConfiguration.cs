using EarnMate.Domain.Entities.Student;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EarnMate.Infrastructure.Persistence.Configuration
{
    public class CollegeConfiguration : IEntityTypeConfiguration<Colleges>
    {
        public void Configure(EntityTypeBuilder<Colleges> builder)
        {
            builder.ToTable("Colleges");
            builder.HasKey(college => college.Id);

            builder.Property(college => college.Name)
                .IsRequired()
                .HasMaxLength(200);

            builder.HasIndex(college => college.Name)
                .IsUnique();

            builder.HasData(
                new Colleges { Id = 1, Name = "Tribhuvan University" },
                new Colleges { Id = 2, Name = "Kathmandu University" },
                new Colleges { Id = 3, Name = "Pulchowk Campus" },
                new Colleges { Id = 4, Name = "Kathmandu Engineering College" },
                new Colleges { Id = 5, Name = "St. Xavier's College" }
                );
        }
    }
}
