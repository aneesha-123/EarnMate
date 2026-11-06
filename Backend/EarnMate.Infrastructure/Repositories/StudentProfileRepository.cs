using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AutoMapper;
using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Student;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories
{
    public class StudentProfileRepository : Repository<StudentProfile>, IStudentProfileRepository
    {
        private readonly EarnMateDbContext _Db;

        public StudentProfileRepository(EarnMateDbContext Db)
            : base(Db) { }

        public Task<bool> CollegeExistAsync(
            int collegeId,
            CancellationToken cancellationToken = default
        )
        {
            return Db.Colleges.AnyAsync(college => college.Id == collegeId);
        }

        public Task<bool> CourseExistAsync(
            int courseId,
            CancellationToken cancellationToken = default
        )
        {
            return Db.Courses.AnyAsync(course => course.Id == courseId, cancellationToken);
        }

        public Task<bool> SemesterExistsAsync(
            int semesterId,
            CancellationToken cancellationToken = default
        )
        {
            return Db.Semesters.AnyAsync(semester => semester.Id == semesterId, cancellationToken);
        }

        public Task<StudentProfileResponse?> GetByUserIdAsync(
            int userId,
            CancellationToken cancellationToken = default
        )
        {
            return (
                from Profile in Db.studentProfiles
                join user in Db.Users on Profile.UserId equals user.Id
                join college in Db.Colleges on Profile.CollegeId equals college.Id
                join course in Db.Courses on Profile.CourseId equals course.Id
                join semester in Db.Semesters on Profile.SemesterId equals semester.Id
                where Profile.UserId == userId
                select new StudentProfileResponse
                {
                    FullName = Profile.FullName,
                    Email = user.Email,
                    Phone = user.PhoneE164,
                    CollegeId = Profile.CollegeId,
                    CollegeName = college.Name,
                    CourseId = Profile.CourseId,
                    CourseName = course.Name,
                    SemesterId = Profile.SemesterId,
                    SemesterName = semester.Name,
                }
            ).FirstOrDefaultAsync(cancellationToken);
        }
    }
}
