using System.Security.Claims;
using EarnMate.Application.Employers;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers
{
    [ApiController]
    [Route("api/v1/employer")]
    [Authorize(Roles = "Employer")]
    public class EmployersController : ControllerBase
    {
        private readonly IEmployerService _employers;

        public EmployersController(IEmployerService employers)
        {
            _employers = employers;
        }

        [HttpGet("me")]
        public async Task<IActionResult> Me(CancellationToken cancellationToken = default)
        {
            var userText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userText, out var userId))
            {
                return Unauthorized(
                    ApiResponse<EmployerProfileResponse>.Fail("Login is required.")
                );
            }

            var profile = await _employers.GetMyProfileAsync(userId, cancellationToken);
            if (profile is null)
            {
                return NotFound(
                    ApiResponse<EmployerProfileResponse>.Fail("Employer profile was not found.")
                );
            }
            return Ok(ApiResponse<EmployerProfileResponse>.Ok(profile));
        }
    }
}
