using System.Security.Claims;
using Asp.Versioning;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/payments")]
[Authorize(Roles = "Employer,Student,Admin")]
public class PaymentPayoutController : ControllerBase
{
    private readonly ITransferService _transfers;

    public PaymentPayoutController(ITransferService transfers)
    {
        _transfers = transfers;
    }

    [HttpGet("{paymentId:int}/payout-eligibility")]
    public async Task<IActionResult> GetPayoutEligibility(
        int paymentId,
        CancellationToken cancellationToken
    )
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Unauthorized(
                ApiResponse<PayoutEligibilityResponse>.Fail("Login is required.")
            );
        }

        var isAdmin = User.IsInRole("Admin");
        var isEmployer = User.IsInRole("Employer");
        var isStudent = User.IsInRole("Student");

        var eligibility = await _transfers.CheckEligibilityAsync(
            paymentId,
            actingStudentUserId: isStudent ? userId : null,
            actingEmployerUserId: isEmployer ? userId : null,
            isAdmin: isAdmin,
            cancellationToken
        );

        if (
            eligibility.BlockingReasons.Count == 1
            && eligibility.BlockingReasons[0] == "Payment was not found."
        )
        {
            return NotFound(
                ApiResponse<PayoutEligibilityResponse>.Fail("Payment was not found.")
            );
        }

        return Ok(ApiResponse<PayoutEligibilityResponse>.Ok(eligibility));
    }
}
