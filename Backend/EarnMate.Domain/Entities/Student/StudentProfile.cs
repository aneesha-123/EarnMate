using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EarnMate.Domain.Entities.Student
{
    public class StudentProfile
    {
        public int UserId { get; set; }
        public string FullName { get; set; }
        public int CollegeId { get; set; }

        public int CourseId { get; set; }
        public int SemesterId {  get; set; }
    }
}
