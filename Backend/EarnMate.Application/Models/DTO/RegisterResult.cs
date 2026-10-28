using EarnMate.Application.Models;

namespace EarnMate.Application.Models.DTO
{
    public class RegisterResult
    {
        public bool Succeeded { get; init; }
        public string? Error { get; init; }

        public int UserId { get; init; }
        public AuthResponseData? Data { get; init; }
    }
}
