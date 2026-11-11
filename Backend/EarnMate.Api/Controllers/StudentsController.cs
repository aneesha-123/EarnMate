using System.Security.Claims;
using System.Text.Json;
using Asp.Versioning;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Students;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[ApiVersion(2.0)]
[Route("api/v{version:apiVersion}/students")]
[Authorize(Roles = "Student")]
public class StudentsController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IStudentService _students;
    private readonly IStudentApplicationService _applications;
    private readonly IValidator<UpdateStudentProfileRequest> _updateValidator;

    public StudentsController(
        IStudentService students,
        IStudentApplicationService applications,
        IValidator<UpdateStudentProfileRequest> updateValidator
    )
    {
        _students = students;
        _applications = applications;
        _updateValidator = updateValidator;
    }

    // V1 contract unchanged — used by the current React client (/api/v1/students/me).
    [HttpGet("me")]
    [MapToApiVersion(1.0)]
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

    // V2 reuses the same service query and adds IsProfileComplete — no duplicated business logic.
    [HttpGet("me")]
    [MapToApiVersion(2.0)]
    public async Task<IActionResult> MeV2(CancellationToken cancellationToken)
    {
        var userIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdText, out var userId))
        {
            return Unauthorized(ApiResponse<StudentProfileV2Response>.Fail("Login is required."));
        }

        var profile = await _students.GetMyProfileV2Async(userId, cancellationToken);
        if (profile is null)
        {
            return NotFound(
                ApiResponse<StudentProfileV2Response>.Fail("Student profile was not found.")
            );
        }

        return Ok(ApiResponse<StudentProfileV2Response>.Ok(profile));
    }

    [HttpPut("me")]
    [MapToApiVersion(1.0)]
    public async Task<IActionResult> UpdateMe(CancellationToken cancellationToken = default)
    {
        var userIdText = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdText, out var userId))
        {
            return Unauthorized(ApiResponse<StudentProfileResponse>.Fail("Login is required."));
        }

        UpdateStudentProfileRequest? request;
        try
        {
            using var reader = new StreamReader(Request.Body);
            var body = await reader.ReadToEndAsync(cancellationToken);
            request = string.IsNullOrWhiteSpace(body)
                ? null
                : JsonSerializer.Deserialize<UpdateStudentProfileRequest>(body, JsonOptions);
        }
        catch (JsonException)
        {
            request = null;
        }

        if (request is null)
        {
            return BadRequest(
                ApiResponse<StudentProfileResponse>.Fail("Profile could not be updated.")
            );
        }

        var validation = await _updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(
                ApiResponse<StudentProfileResponse>.Fail(
                    "Validation failed",
                    validation.Errors.Select(error => error.ErrorMessage)
                )
            );
        }

        var result = await _students.UpdateMyProfileAsync(userId, request, cancellationToken);
        if (!result.Succeeded || result.Profile is null)
        {
            return BadRequest(
                ApiResponse<StudentProfileResponse>.Fail(
                    result.Error ?? "Profile could not be updated."
                )
            );
        }

        return Ok(ApiResponse<StudentProfileResponse>.Ok(result.Profile, "Profile updated."));
    }

    [HttpGet("applications")]
    [MapToApiVersion(1.0)]
    public async Task<IActionResult> ListApplications(
        [FromQuery] string? status,
        [FromQuery] string? keyword,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 5,
        CancellationToken cancellationToken = default
    )
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var studentUserId))
        {
            return Unauthorized(
                ApiResponse<StudentApplicationListResult>.Fail("Login is required.")
            );
        }

        var result = await _applications.ListAsync(
            studentUserId,
            new StudentApplicationListQuery
            {
                Status = status,
                Keyword = keyword,
                Page = page,
                PageSize = pageSize,
            },
            cancellationToken
        );

        return Ok(ApiResponse<StudentApplicationListResult>.Ok(result));
    }

    // Look up the QR for one hired application. Does not create a code.
    // generated=false means the student is hired but the shop has not generated a QR yet.
    [HttpGet("applications/{id:int}/qr")]
    [MapToApiVersion(1.0)]
    public async Task<IActionResult> ApplicationQr(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var studentUserId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var result = await _applications.GetQrAsync(studentUserId, id, cancellationToken);
        // Null means this application is not this student's, or the student is not hired.
        if (result is null)
        {
            return NotFound(ApiResponse<object>.Fail("Application was not found."));
        }

        return Ok(ApiResponse<CandidateQrResult>.Ok(result));
    }

    [HttpPost("applications/{id:int}/accept")]
    [MapToApiVersion(1.0)]
    public async Task<IActionResult> OfferAccept(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var studentUserId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var result = await _applications.OfferAcceptAsync(studentUserId, id, cancellationToken);
        if (result == 0)
        {
            return NotFound(ApiResponse<object>.Fail("Application was not found."));
        }

        if (result == 2)
        {
            return BadRequest(ApiResponse<object>.Fail("Only an offered shift can be accepted."));
        }

        if (result == 3)
        {
            return BadRequest(ApiResponse<object>.Fail("This offer was already accepted."));
        }

        return Ok(
            ApiResponse<object>.Ok(
                new
                {
                    id,
                    status = "offered",
                    accepted = true,
                },
                "Offer accepted."
            )
        );
    }

    [HttpPost("applications")]
    [MapToApiVersion(1.0)]
    public async Task<IActionResult> Apply(
        StudentApplyRequest request,
        CancellationToken cancellationToken
    )
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var studentUserId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var result = await _applications.ApplyAsync(
            studentUserId,
            request.ShiftId,
            cancellationToken
        );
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
