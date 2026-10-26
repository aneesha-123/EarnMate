using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Domain.Entities.Student;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration
{
    public class SemesterConfiguration : IEntityTypeConfiguration<Semesters>
    {
        public void Configure(EntityTypeBuilder<Semesters> builder)
        {
            builder.ToTable("Semesters");
            builder.HasKey(sem => sem.Id);

            builder.Property(sem => sem.Name).IsRequired().HasMaxLength(50);

            builder.HasIndex(sem => sem.Number).IsUnique();

            builder.HasData(
                new Semesters
                {
                    Id = 1,
                    Name = "1st Semester",
                    Number = 1,
                },
                new Semesters
                {
                    Id = 2,
                    Name = "2nd Semester",
                    Number = 2,
                },
                new Semesters
                {
                    Id = 3,
                    Name = "3rd Semester",
                    Number = 3,
                },
                new Semesters
                {
                    Id = 4,
                    Name = "4th Semester",
                    Number = 4,
                },
                new Semesters
                {
                    Id = 5,
                    Name = "5th Semester",
                    Number = 5,
                },
                new Semesters
                {
                    Id = 6,
                    Name = "6th Semester",
                    Number = 6,
                },
                new Semesters
                {
                    Id = 7,
                    Name = "7th Semester",
                    Number = 7,
                },
                new Semesters
                {
                    Id = 8,
                    Name = "8th Semester",
                    Number = 8,
                }
            );
        }
    }
}
