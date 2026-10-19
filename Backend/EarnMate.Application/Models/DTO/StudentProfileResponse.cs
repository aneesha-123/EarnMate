using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EarnMate.Application.Models.DTO
{
    public class StudentProfileResponse
    {
        public string FullName { get; init; } = string.Empty;
        public string? Email { get; init; }
        public string? Phone { get; init; }
        public string CollegeName { get; init; } = string.Empty;
        public string CourseName { get; init; } = string.Empty;
        public string SemesterName { get; init; } = string.Empty;
    }
}
