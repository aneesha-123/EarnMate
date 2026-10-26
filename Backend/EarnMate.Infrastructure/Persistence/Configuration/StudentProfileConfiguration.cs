using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Domain.Entities.Auth;
using EarnMate.Domain.Entities.Student;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration
{
    public class StudentProfileConfiguration : IEntityTypeConfiguration<StudentProfile>
    {
        public void Configure(EntityTypeBuilder<StudentProfile> builder)
        {
            builder.ToTable("StudentProfile");
            builder.HasKey(profile => profile.UserId);

            builder.Property(profile => profile.FullName).IsRequired().HasMaxLength(150);

            builder
                .HasOne<User>()
                .WithOne()
                .HasForeignKey<StudentProfile>(profile => profile.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            builder
                .HasOne<Colleges>()
                .WithMany()
                .HasForeignKey(profile => profile.CollegeId)
                .OnDelete(DeleteBehavior.Restrict);

            builder
                .HasOne<Courses>()
                .WithMany()
                .HasForeignKey(profile => profile.CourseId)
                .OnDelete(DeleteBehavior.Restrict);

            builder
                .HasOne<Semesters>()
                .WithMany()
                .HasForeignKey(profile => profile.SemesterId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
