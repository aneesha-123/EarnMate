using Asp.Versioning;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace EarnMate.Api.Controllers;

/// <summary>
/// Employer-owned payout initiation for completed hired shifts.
/// Does not replace AdminTransfersController.
/// </summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/employer/transfers")]
[Authorize(Roles = "Employer")]
public class EmployerTransfersController : ControllerBase
{
    private readonly ITransferService _transfers;

    public EmployerTransfersController(ITransferService transfers)
    {
        _transfers = transfers;
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateTransferRequest request,
        CancellationToken cancellationToken
    )
    {
        if (
            !int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out var employerUserId
            )
            || employerUserId <= 0
        )
        {
            return Unauthorized(ApiResponse<TransferResponse>.Fail("Login is required."));
        }

        if (
            !Request.Headers.TryGetValue("Idempotency-Key", out var keyValues)
            || string.IsNullOrWhiteSpace(keyValues.FirstOrDefault())
        )
        {
            return BadRequest(
                ApiResponse<TransferResponse>.Fail("Idempotency-Key header is required.")
            );
        }

        if (request.PaymentId <= 0)
        {
            return BadRequest(ApiResponse<TransferResponse>.Fail("PaymentId is required."));
        }

        var result = await _transfers.CreateForEmployerAsync(
            employerUserId,
            request.PaymentId,
            keyValues.ToString()!,
            cancellationToken
        );
        return Map(result);
    }

    private IActionResult Map(TransferOperationResult result)
    {
        if (result.FeatureDisabled)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                ApiResponse<TransferResponse>.Fail(
                    result.Error ?? "Student transfers are disabled."
                )
            );
        }

        if (result.NotFound)
        {
            return NotFound(
                ApiResponse<TransferResponse>.Fail(result.Error ?? "Payment or transfer was not found.")
            );
        }

        if (result.Conflict)
        {
            return Conflict(
                new ApiResponse<TransferResponse>
                {
                    Success = false,
                    Message = result.Error ?? "Transfer conflict.",
                    Data = result.Data,
                    Errors = new List<string> { result.Error ?? "Transfer conflict." },
                }
            );
        }

        if (!result.Succeeded || result.Data is null)
        {
            return BadRequest(
                ApiResponse<TransferResponse>.Fail(result.Error ?? "Transfer request failed.")
            );
        }

        // Never claim Paid here — only return provider/local transfer status from the service.
        return Ok(
            ApiResponse<TransferResponse>.Ok(
                result.Data,
                "Transfer request accepted. Status is confirmed by the server."
            )
        );
    }
}
