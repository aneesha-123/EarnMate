using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EarnMate.Application.Models.DTO
{
    public class LoginResult
    {
        public bool Succeeded { get; set; }

        public string? Error { get; set; }

        public int UserId { get; set; }
        public string Role { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
    }
}
