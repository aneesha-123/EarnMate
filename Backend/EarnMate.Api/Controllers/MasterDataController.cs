using Asp.Versioning;
using EarnMate.Application.MasterData;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}")]
public class MasterDataController : ControllerBase
{
    private readonly IMasterDataService _masterData;

    public MasterDataController(IMasterDataService masterData)
    {
        _masterData = masterData;
    }

    [HttpGet("colleges")]
    public async Task<IActionResult> GetColleges(CancellationToken cancellationToken = default)
    {
        var colleges = await _masterData.GetCollegesAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<LookupItem>>.Ok(colleges));
    }

    [HttpGet("courses")]
    public async Task<IActionResult> GetCourses(CancellationToken cancellationToken)
    {
        var courses = await _masterData.GetCoursesAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<LookupItem>>.Ok(courses));
    }

    [HttpGet("semesters")]
    public async Task<IActionResult> GetSemesters(CancellationToken cancellationToken)
    {
        var semesters = await _masterData.GetSemestersAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<LookupItem>>.Ok(semesters));
    }

    [HttpGet("business-categories")]
    public async Task<IActionResult> GetBusinessCategories(CancellationToken cancellationToken)
    {
        var categories = await _masterData.GetBusinessCategoriesAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<LookupItem>>.Ok(categories));
    }

    [HttpGet("hubs")]
    public async Task<IActionResult> GetHubs(CancellationToken cancellationToken)
    {
        var hubs = await _masterData.GetHubsAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<LookupItem>>.Ok(hubs));
    }

    [HttpGet("shift-roles")]
    public async Task<IActionResult> GetShiftRoles(CancellationToken cancellationToken)
    {
        var roles = await _masterData.GetShiftRolesAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<LookupItem>>.Ok(roles));
    }

    [HttpGet("skills")]
    public async Task<IActionResult> GetSkills(CancellationToken cancellationToken)
    {
        var skills = await _masterData.GetSkillsAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<LookupItem>>.Ok(skills));
    }

    [HttpGet("hourly-rates")]
    public async Task<IActionResult> GetHourlyRates(CancellationToken cancellationToken)
    {
        var rates = await _masterData.GetHourlyRatesAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<HourlyRateItem>>.Ok(rates));
    }
}
