using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Domain.Entities.Auth;

namespace EarnMate.Application.Models.DTO
{
    public class RegisterRequest
    {
        public string FullName { get; set; } = string.Empty;
        public int CollegeId { get; set; }
        public int CourseId { get; set; }
        public int SemesterId { get; set; }
        public string BusinessName { get; set; } = string.Empty;
        public int BusinessCategoryId { get; set; }
        public int HubId { get; set; }
        public string PanNumber { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public bool AcceptedTerms { get; set; }
        public string? Email { get; set; }
        public string? PhoneE164 { get; set; }
        public string Password { get; set; } = string.Empty;
        public RoleModeEnum RoleMode { get; set; }
    }
}
