using Asp.Versioning;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/transfers")]
[Authorize(Roles = "Admin")]
public class AdminTransfersController : ControllerBase
{
    private readonly ITransferService _transfers;

    public AdminTransfersController(ITransferService transfers)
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
            !Request.Headers.TryGetValue("Idempotency-Key", out var keyValues)
            || string.IsNullOrWhiteSpace(keyValues.FirstOrDefault())
        )
        {
            return BadRequest(
                ApiResponse<TransferResponse>.Fail("Idempotency-Key header is required.")
            );
        }

        var result = await _transfers.CreateAsync(
            request.PaymentId,
            keyValues.ToString()!,
            isAdmin: true,
            cancellationToken
        );
        return Map(result, "Transfer request accepted");
    }

    [HttpPost("{id:int}/sync")]
    public async Task<IActionResult> Sync(int id, CancellationToken cancellationToken)
    {
        var result = await _transfers.SyncAsync(id, isAdmin: true, cancellationToken);
        return Map(result, "Transfer status synced");
    }

    [HttpPost("retry")]
    public async Task<IActionResult> Retry(
        [FromBody] CreateTransferRequest request,
        CancellationToken cancellationToken
    )
    {
        if (
            !Request.Headers.TryGetValue("Idempotency-Key", out var keyValues)
            || string.IsNullOrWhiteSpace(keyValues.FirstOrDefault())
        )
        {
            return BadRequest(
                ApiResponse<TransferResponse>.Fail("Idempotency-Key header is required.")
            );
        }

        var result = await _transfers.RetryFailedAsync(
            request.PaymentId,
            keyValues.ToString()!,
            isAdmin: true,
            cancellationToken
        );
        return Map(result, "Transfer retry accepted");
    }

    private IActionResult Map(TransferOperationResult result, string successMessage)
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
                ApiResponse<TransferResponse>.Fail(result.Error ?? "Transfer was not found.")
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

        return Ok(ApiResponse<TransferResponse>.Ok(result.Data, successMessage));
    }
}
