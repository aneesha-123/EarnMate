using System.Security.Claims;
using Asp.Versioning;
using EarnMate.Application.Employers;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/employer/roster")]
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

    // Scan a student QR. First scan checks in; second scan checks out while the window is open.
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

        if (status == CheckInScanStatus.CheckoutWindowClosed)
        {
            return BadRequest(
                ApiResponse<object>.Fail(
                    "Check-out scan window has closed. Approve the missing check-out from the roster."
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

        var message =
            result!.Action == "CheckOut"
                ? "Student checked out successfully."
                : "Student checked in successfully.";

        return Ok(ApiResponse<CheckInScanResult>.Ok(result, message));
    }

    // Employer approves a missing check-out when the QR scan window has closed.
    [HttpPost("{applicationId:int}/correct-checkout")]
    public async Task<IActionResult> CorrectCheckout(
        int applicationId,
        [FromBody] CorrectCheckoutRequest? request,
        CancellationToken cancellationToken = default
    )
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var (status, result) = await _roster.CorrectCheckoutAsync(
            employerUserId,
            applicationId,
            request?.CheckedOutAt,
            cancellationToken
        );

        if (status == CheckoutCorrectionStatus.NotFound)
        {
            return NotFound(ApiResponse<object>.Fail("Hired student was not found on your roster."));
        }

        if (status == CheckoutCorrectionStatus.NotCheckedIn)
        {
            return BadRequest(
                ApiResponse<object>.Fail("Student must be checked in before approving check-out.")
            );
        }

        if (status == CheckoutCorrectionStatus.AlreadyCompleted)
        {
            return BadRequest(
                ApiResponse<object>.Fail("This student already completed check-out.")
            );
        }

        if (status == CheckoutCorrectionStatus.InvalidTime)
        {
            return BadRequest(
                ApiResponse<object>.Fail("Check-out time must be after check-in time.")
            );
        }

        return Ok(
            ApiResponse<CheckoutCorrectionResult>.Ok(
                result!,
                "Missing check-out approved."
            )
        );
    }
}
