using EarnMate.Application.Contracts;
using EarnMate.Domain.Entities.Student;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EarnMate.Infrastructure.Repositories
{
    public class StudentProfileRepository : Repository<StudentProfile>, IStudentProfileRepository
    {
        private readonly EarnMateDbContext _Db;

        public StudentProfileRepository(EarnMateDbContext Db) : base(Db) 
        {
            
        }

        public   Task<bool> CollegeExistAsync(int collegeId, CancellationToken cancellationToken = default)
        {
            return  Db.Colleges.AnyAsync(college => college.Id == collegeId);
        }

        public Task<bool> CourseExistAsync(int courseId, CancellationToken cancellationToken = default)
        {
            return Db.Courses.AnyAsync(course => course.Id == courseId, cancellationToken);
        }
        public Task<bool> SemesterExistsAsync(int semesterId, CancellationToken cancellationToken = default)
        {
            return Db.Semesters.AnyAsync(semester => semester.Id == semesterId, cancellationToken);
        }
    }
}
