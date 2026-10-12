using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EarnMate.Application.Models.DTO
{
    public class RegisterResult
    {
        public bool Succeeded { get; init; }
        public string? Error { get; init; }

        public int UserId { get; init; }
    }
}
