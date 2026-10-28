using System.Security.Claims;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Students;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[Route("api/v1/students")]
[Authorize(Roles = "Student")]
public class StudentsController : ControllerBase
{
    private readonly IStudentService _students;

    public StudentsController(IStudentService students)
    {
        _students = students;
    }

    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var userIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdText, out var userId))
        {
            return Unauthorized(ApiResponse<StudentProfileResponse>.Fail("Login is required."));
        }

        var profile = await _students.GetMyProfileAsync(userId, cancellationToken);
        if (profile is null)
        {
            return NotFound(
                ApiResponse<StudentProfileResponse>.Fail("Student profile was not found.")
            );
        }

        return Ok(ApiResponse<StudentProfileResponse>.Ok(profile));
    }
}
