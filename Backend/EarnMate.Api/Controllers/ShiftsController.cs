using System.Security.Claims;
using Asp.Versioning;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Shifts;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/shifts")]
[Authorize(Roles = "Employer")]
public class ShiftsController : ControllerBase
{
    private readonly IShiftService _shifts;
    private readonly IValidator<SaveShiftRequest> _validator;

    public ShiftsController(IShiftService shifts, IValidator<SaveShiftRequest> validator)
    {
        _shifts = shifts;
        _validator = validator;
    }

    [HttpPost]
    public async Task<IActionResult> SaveDraft(
        SaveShiftRequest request,
        CancellationToken cancellationToken
    )
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(
                ApiResponse<ShiftResponse>.Fail(
                    "Validation failed",
                    validation.Errors.Select(error => error.ErrorMessage)
                )
            );
        }

        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<ShiftResponse>.Fail("Login is required."));
        }

        var result = await _shifts.SaveDraftAsync(employerUserId, request, cancellationToken);
        if (!result.Succeeded || result.Data is null)
        {
            return BadRequest(
                ApiResponse<ShiftResponse>.Fail(result.Error ?? "Shift could not be saved.")
            );
        }

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<ShiftResponse>.Ok(result.Data, "Draft saved")
        );
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<List<EmployerShiftSummary>>.Fail("Login is required."));
        }

        var shifts = await _shifts.ListAsync(employerUserId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<EmployerShiftSummary>>.Ok(shifts));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<ShiftResponse>.Fail("Login is required."));
        }

        var shift = await _shifts.GetAsync(employerUserId, id, cancellationToken);
        if (shift is null)
        {
            return NotFound(ApiResponse<ShiftResponse>.Fail("Shift was not found."));
        }

        return Ok(ApiResponse<ShiftResponse>.Ok(shift));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id,
        SaveShiftRequest request,
        CancellationToken cancellationToken
    )
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(
                ApiResponse<ShiftResponse>.Fail(
                    "Validation failed",
                    validation.Errors.Select(error => error.ErrorMessage)
                )
            );
        }

        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<ShiftResponse>.Fail("Login is required."));
        }

        var result = await _shifts.UpdateAsync(employerUserId, id, request, cancellationToken);
        if (result.NotFound)
        {
            return NotFound(ApiResponse<ShiftResponse>.Fail(result.Error ?? "Shift was not found."));
        }

        if (result.Conflict)
        {
            return Conflict(
                ApiResponse<ShiftResponse>.Fail(
                    result.Error ?? "Shift update conflicts with existing payment records."
                )
            );
        }

        if (!result.Succeeded || result.Data is null)
        {
            return BadRequest(
                ApiResponse<ShiftResponse>.Fail(result.Error ?? "Shift could not be updated.")
            );
        }

        return Ok(ApiResponse<ShiftResponse>.Ok(result.Data, "Shift updated"));
    }

    [HttpPost("{id:int}/publish")]
    public async Task<IActionResult> Publish(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var employerUserId))
        {
            return Unauthorized(ApiResponse<ShiftResponse>.Fail("Login is required."));
        }

        var result = await _shifts.PublishAsync(employerUserId, id, cancellationToken);
        if (result.NotFound)
        {
            return NotFound(
                ApiResponse<ShiftResponse>.Fail(result.Error ?? "Shift was not found.")
            );
        }

        if (result.Conflict)
        {
            var message =
                result.Error ?? "Cannot publish this shift. All student slots must have funded payments.";
            return Conflict(
                new ApiResponse<PublishShiftConflictData>
                {
                    Success = false,
                    Message = message,
                    Data = new PublishShiftConflictData
                    {
                        UnfundedSlots = result.UnfundedSlots ?? Array.Empty<int>(),
                    },
                    Errors = new List<string> { message },
                }
            );
        }

        if (!result.Succeeded || result.Data is null)
        {
            return BadRequest(
                ApiResponse<ShiftResponse>.Fail(result.Error ?? "Shift could not be published.")
            );
        }

        return Ok(ApiResponse<ShiftResponse>.Ok(result.Data, "Shift published"));
    }
}
