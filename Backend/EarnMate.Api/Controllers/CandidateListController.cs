using System.Security.Claims;
using Asp.Versioning;
using EarnMate.Application.Candidates;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/employer/candidates")]
[Authorize(Roles = "Employer")]
public class CandidateListController : ControllerBase
{
    private readonly ICandidateListService _candidates;

    public CandidateListController(ICandidateListService candidates)
    {
        _candidates = candidates;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] string? keyword,
        [FromQuery] int? collegeId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 5,
        CancellationToken cancellationToken = default
    )
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<CandidateListResult>.Fail("Login is required."));
        }

        var result = await _candidates.ListAsync(
            employerUserId,
            new CandidateListQuery
            {
                Status = status,
                Keyword = keyword,
                CollegeId = collegeId,
                Page = page,
                PageSize = pageSize,
            },
            cancellationToken
        );

        return Ok(ApiResponse<CandidateListResult>.Ok(result));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<CandidateDetail>.Fail("Login is required."));
        }

        var candidate = await _candidates.GetAsync(employerUserId, id, cancellationToken);
        if (candidate is null)
        {
            return NotFound(ApiResponse<CandidateDetail>.Fail("Candidate was not found."));
        }

        return Ok(ApiResponse<CandidateDetail>.Ok(candidate));
    }

    [HttpPost("{id:int}/shortlist")]
    public async Task<IActionResult> Shortlist(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var updated = await _candidates.ShortlistAsync(employerUserId, id, cancellationToken);
        if (!updated)
        {
            return NotFound(ApiResponse<object>.Fail("Candidate was not found."));
        }

        return Ok(
            ApiResponse<object>.Ok(new { id, status = "shortlisted" }, "Candidate shortlisted.")
        );
    }

    [HttpPost("{id:int}/offer")]
    public async Task<IActionResult> Offer(
        int id,
        CandidateOfferRequest request,
        CancellationToken cancellationToken
    )
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var result = await _candidates.OfferAsync(
            employerUserId,
            id,
            request.ShiftId,
            cancellationToken
        );

        if (result == 0)
        {
            return NotFound(ApiResponse<object>.Fail("Candidate was not found."));
        }

        if (result == 2)
        {
            return BadRequest(ApiResponse<object>.Fail("Choose a published shift you own."));
        }

        if (result == 3)
        {
            return BadRequest(
                ApiResponse<object>.Fail("This candidate can no longer be offered a shift.")
            );
        }

        return Ok(
            ApiResponse<object>.Ok(
                new
                {
                    id,
                    shiftId = request.ShiftId,
                    status = "offered",
                },
                "Shift offer sent."
            )
        );
    }

    [HttpPost("{id:int}/hire")]
    public async Task<IActionResult> Hire(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var result = await _candidates.HireAsync(employerUserId, id, cancellationToken);
        if (result.Updated == 0)
        {
            return NotFound(ApiResponse<object>.Fail("Candidate was not found."));
        }

        if (result.Updated == 2)
        {
            return BadRequest(
                ApiResponse<object>.Fail("Send a shift offer before placing the wage in escrow.")
            );
        }

        if (result.Updated == 4)
        {
            return BadRequest(
                ApiResponse<object>.Fail("The student has not accepted this offer yet.")
            );
        }

        if (result.IsConflict)
        {
            var message =
                result.Error
                ?? result.Updated switch
                {
                    3 => "This shift already has enough students.",
                    5 => "No available funded payment slot for this shift.",
                    6 => "This application is already hired.",
                    7 => "This student is already hired for this shift.",
                    8 => "The application or payment slot was modified by another request. Refresh and try again.",
                    _ => "Hiring conflicts with current shift or payment state.",
                };
            return Conflict(
                new ApiResponse<object>
                {
                    Success = false,
                    Message = message,
                    Data = new
                    {
                        id,
                        shiftId = result.ShiftId,
                        paymentId = result.PaymentId,
                        slotNumber = result.SlotNumber,
                    },
                    Errors = new List<string> { message },
                }
            );
        }

        return Ok(
            ApiResponse<object>.Ok(
                new
                {
                    id = result.ApplicationId ?? id,
                    applicationId = result.ApplicationId ?? id,
                    studentUserId = result.StudentUserId,
                    shiftId = result.ShiftId,
                    paymentId = result.PaymentId,
                    slotNumber = result.SlotNumber,
                    status = "hired",
                    escrowAmount = result.EscrowAmount,
                },
                "Wage placed in escrow."
            )
        );
    }

    // Look up the QR for one hired application. Does not create a code.
    // generated=false means the student is hired but no QR exists yet.
    // generated=true returns the same token so the page can draw View QR.
    [HttpGet("{id:int}/qr")]
    public async Task<IActionResult> Qr(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var result = await _candidates.GetQrAsync(employerUserId, id, cancellationToken);
        // Null means this application is not this employer's, or the student is not hired.
        if (result is null)
        {
            return NotFound(ApiResponse<object>.Fail("Candidate was not found."));
        }

        return Ok(ApiResponse<CandidateQrResult>.Ok(result));
    }

    // Create one QR for this hired student and shift. A second call returns the existing code.
    // The QR image contains only a random token. StudentId, ShiftId, and EmployerId stay on the row.
    [HttpPost("{id:int}/qr")]
    public async Task<IActionResult> GenerateQr(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var (status, qr) = await _candidates.IssueQrAsync(employerUserId, id, cancellationToken);
        if (status == CandidateQrIssueStatus.Missing)
        {
            return NotFound(ApiResponse<object>.Fail("Candidate was not found."));
        }

        // Hire (Confirm & Place in Escrow) must succeed before a QR can be created.
        if (status == CandidateQrIssueStatus.NotHired || qr is null)
        {
            return BadRequest(
                ApiResponse<object>.Fail("Lock the wage before generating a QR code.")
            );
        }

        // Created is true only for the first save. A repeat request says the code is already ready.
        return Ok(
            ApiResponse<CandidateQrResult>.Ok(
                qr,
                qr.Created ? "QR code generated." : "QR code is ready."
            )
        );
    }

    // Replace the QR token for a hired student. The previous code can no longer be scanned.
    [HttpPost("{id:int}/qr/regenerate")]
    public async Task<IActionResult> RegenerateQr(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var (status, qr) = await _candidates.RegenerateQrAsync(employerUserId, id, cancellationToken);
        if (status == CandidateQrIssueStatus.Missing)
        {
            return NotFound(ApiResponse<object>.Fail("Candidate was not found."));
        }

        if (status == CandidateQrIssueStatus.NotHired || qr is null)
        {
            return BadRequest(
                ApiResponse<object>.Fail("Lock the wage before regenerating a QR code.")
            );
        }

        return Ok(ApiResponse<CandidateQrResult>.Ok(qr, "QR code regenerated."));
    }

    [HttpPost("{id:int}/decline")]
    public async Task<IActionResult> Decline(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var result = await _candidates.DeclineAsync(employerUserId, id, cancellationToken);
        if (result == 0)
        {
            return NotFound(ApiResponse<object>.Fail("Candidate was not found."));
        }

        if (result == 2)
        {
            return BadRequest(ApiResponse<object>.Fail("A hired candidate stays on the shift."));
        }

        return Ok(ApiResponse<object>.Ok(new { id, status = "declined" }, "Candidate declined."));
    }

    [HttpPost("invite")]
    public async Task<IActionResult> Invite(
        CandidateInviteRequest request,
        CancellationToken cancellationToken
    )
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Login is required."));
        }

        var result = await _candidates.InviteAsync(
            employerUserId,
            request.StudentUserId,
            request.ShiftId,
            cancellationToken
        );

        if (result.Updated == 0)
        {
            return BadRequest(ApiResponse<object>.Fail("Choose a published shift you own."));
        }

        if (result.Updated == 2)
        {
            return NotFound(ApiResponse<object>.Fail("Student was not found."));
        }

        if (result.Updated == 3)
        {
            return BadRequest(
                ApiResponse<object>.Fail("This student already has an application for that shift.")
            );
        }

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<object>.Ok(
                new
                {
                    id = result.ApplicationId,
                    studentUserId = request.StudentUserId,
                    shiftId = request.ShiftId,
                    status = "offered",
                },
                "Shift invite sent."
            )
        );
    }
}
