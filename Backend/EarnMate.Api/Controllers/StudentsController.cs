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
    private readonly IStudentApplicationService _applications;

    public StudentsController(IStudentService students, IStudentApplicationService applications)
    {
        _students = students;
        _applications = applications;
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

    [HttpPost("applications")]
    public async Task<IActionResult> Apply(
        StudentApplyRequest request,
        CancellationToken cancellationToken
    )
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var studentUserId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var result = await _applications.ApplyAsync(studentUserId, request.ShiftId, cancellationToken);
        if (result.Updated == 0)
        {
            return BadRequest(ApiResponse<object>.Fail("Choose a published shift."));
        }

        if (result.Updated == 2)
        {
            return NotFound(ApiResponse<object>.Fail("Student profile was not found."));
        }

        if (result.Updated == 3)
        {
            return BadRequest(ApiResponse<object>.Fail("You already applied to this shift."));
        }

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<object>.Ok(
                new
                {
                    id = result.ApplicationId,
                    shiftId = request.ShiftId,
                    status = "review",
                },
                "Application sent."
            )
        );
    }
}
