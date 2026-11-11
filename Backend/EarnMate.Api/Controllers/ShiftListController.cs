using System.Security.Claims;
using Asp.Versioning;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Shifts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/shiftList")]
[Authorize(Roles = "Student")]
public class ShiftListController : ControllerBase
{
    private readonly IShiftListService _shifts;

    public ShiftListController(IShiftListService shifts)
    {
        _shifts = shifts;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? keyword,
        [FromQuery] int? hubId,
        [FromQuery] int? businessCategoryId,
        [FromQuery] int? minRate,
        [FromQuery] int? maxRate,
        [FromQuery] string? window,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 5,
        CancellationToken cancellationToken = default
    )
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var studentUserId))
        {
            return Unauthorized(ApiResponse<ShiftListResult>.Fail("Login is required."));
        }

        var result = await _shifts.ListAsync(
            new ShiftListQuery
            {
                Keyword = keyword,
                HubId = hubId,
                BusinessCategoryId = businessCategoryId,
                MinRate = minRate,
                MaxRate = maxRate,
                Window = window,
                Page = page,
                PageSize = pageSize,
                StudentUserId = studentUserId,
            },
            cancellationToken
        );

        return Ok(ApiResponse<ShiftListResult>.Ok(result));
    }
}
