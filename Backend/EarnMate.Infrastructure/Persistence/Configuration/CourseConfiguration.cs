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
    public class CourseConfiguration :IEntityTypeConfiguration<Courses>
    {
        public void Configure(EntityTypeBuilder<Courses> builder)
        {
            builder.ToTable("Courses");
            builder.HasKey(course => course.Id);

            builder.Property(course => course.Name)
                .IsRequired()
                .HasMaxLength(200);

            builder.HasIndex(course => course.Name)
                .IsUnique();

            builder.HasData(
                new Courses { Id = 1, Name = "B.E. Computer Engineering" },
                new Courses { Id = 2, Name = "B.E. Civil Engineering" },
                new Courses { Id = 3, Name = "BCA" },
                new Courses { Id = 4, Name = "BBA" },
                new Courses { Id = 5, Name = "BSc CSIT" }
                );
        }
    }
}
