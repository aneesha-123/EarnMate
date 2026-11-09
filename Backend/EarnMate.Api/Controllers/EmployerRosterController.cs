using System.Security.Claims;
using EarnMate.Application.Employers;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[Route("api/v1/employer/roster")]
[Authorize(Roles = "Employer")]
public class EmployerRosterController : ControllerBase
{
    private readonly IEmployerRosterService _roster;

    public EmployerRosterController(IEmployerRosterService roster)
    {
        _roster = roster;
    }

    // Weekly hired-student roster with attendance times for the signed-in employer.
    [HttpGet]
    public async Task<IActionResult> Weekly(
        [FromQuery] DateTime? weekStart,
        CancellationToken cancellationToken = default
    )
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<EmployerRosterResult>.Fail("Login is required."));
        }

        var result = await _roster.GetWeeklyRosterAsync(employerUserId, weekStart, cancellationToken);
        return Ok(ApiResponse<EmployerRosterResult>.Ok(result));
    }

    // Scan a student QR. Token is hashed and matched to ShiftCheckInCode for this employer.
    [HttpPost("scan")]
    public async Task<IActionResult> Scan(
        [FromBody] CheckInScanRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var (status, result) = await _roster.CheckInFromQrAsync(
            employerUserId,
            request.Token,
            cancellationToken
        );

        if (status == CheckInScanStatus.Invalid)
        {
            return BadRequest(ApiResponse<object>.Fail("Invalid QR code."));
        }

        if (status == CheckInScanStatus.NotHired)
        {
            return BadRequest(
                ApiResponse<object>.Fail("Lock the wage before checking this student in.")
            );
        }

        if (status == CheckInScanStatus.Expired)
        {
            return BadRequest(
                ApiResponse<object>.Fail(
                    "This QR code has expired. Check-in is only open from 30 minutes before the shift starts until 60 minutes after it ends."
                )
            );
        }

        if (status == CheckInScanStatus.Duplicate)
        {
            return BadRequest(
                ApiResponse<object>.Fail("This student is already checked in.")
            );
        }

        if (status == CheckInScanStatus.AlreadyCompleted)
        {
            return BadRequest(
                ApiResponse<object>.Fail("This student already completed check-out.")
            );
        }

        return Ok(
            ApiResponse<CheckInScanResult>.Ok(result!, "Student checked in successfully.")
        );
    }
}
