using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Student;

namespace EarnMate.Application.Contracts
{
    public interface IStudentProfileRepository : IRepository<StudentProfile>
    {
        Task<bool> CollegeExistAsync(int collegeId, CancellationToken cancellationToken = default);
        Task<bool> CourseExistAsync(int courseId, CancellationToken cancellationToken = default);
        Task<bool> SemesterExistsAsync(
            int semesterId,
            CancellationToken cancellationToken = default
        );
        Task<StudentProfileResponse?> GetByUserIdAsync(
            int userId,
            CancellationToken cancellationToken = default
        );
    }
}
