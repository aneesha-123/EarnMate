using EarnMate.Domain.Entities.Auth;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EarnMate.Application.Models.DTO
{
    public class RegisterRequest
    {
        public string FullName { get; set; }
        public int CollegeId { get; set; }
        public int CourseId { get; set; }
        public int SemesterId { get; set; }
        public string? Email { get; set; }
        public string? PhoneE164 { get; set; }
        public string Password { get; set; } = string.Empty;
        public RoleModeEnum RoleMode { get; set; }
    }
}
