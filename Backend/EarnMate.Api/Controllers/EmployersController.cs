using System.Security.Claims;
using System.Text.Json;
using Asp.Versioning;
using EarnMate.Application.Employers;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers
{
    [ApiController]
    [ApiVersion(1.0)]
    [Route("api/v{version:apiVersion}/employer")]
    [Authorize(Roles = "Employer")]
    public class EmployersController : ControllerBase
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        private readonly IEmployerService _employers;
        private readonly IValidator<UpdateEmployerProfileRequest> _updateValidator;

        public EmployersController(
            IEmployerService employers,
            IValidator<UpdateEmployerProfileRequest> updateValidator
        )
        {
            _employers = employers;
            _updateValidator = updateValidator;
        }

        [HttpGet("me")]
        public async Task<IActionResult> Me(CancellationToken cancellationToken = default)
        {
            var userText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userText, out var userId))
            {
                return Unauthorized(
                    ApiResponse<EmployerProfileResponse>.Fail("Login is required.")
                );
            }

            var profile = await _employers.GetMyProfileAsync(userId, cancellationToken);
            if (profile is null)
            {
                return NotFound(
                    ApiResponse<EmployerProfileResponse>.Fail("Employer profile was not found.")
                );
            }
            return Ok(ApiResponse<EmployerProfileResponse>.Ok(profile));
        }

        [HttpPut("me")]
        public async Task<IActionResult> UpdateMe(CancellationToken cancellationToken = default)
        {
            var userText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userText, out var userId))
            {
                return Unauthorized(
                    ApiResponse<EmployerProfileResponse>.Fail("Login is required.")
                );
            }

            UpdateEmployerProfileRequest? request;
            try
            {
                using var reader = new StreamReader(Request.Body);
                var body = await reader.ReadToEndAsync(cancellationToken);
                request = string.IsNullOrWhiteSpace(body)
                    ? null
                    : JsonSerializer.Deserialize<UpdateEmployerProfileRequest>(body, JsonOptions);
            }
            catch (JsonException)
            {
                request = null;
            }

            if (request is null)
            {
                return BadRequest(
                    ApiResponse<EmployerProfileResponse>.Fail("Profile could not be updated.")
                );
            }

            var validation = await _updateValidator.ValidateAsync(request, cancellationToken);
            if (!validation.IsValid)
            {
                return BadRequest(
                    ApiResponse<EmployerProfileResponse>.Fail(
                        "Validation failed",
                        validation.Errors.Select(error => error.ErrorMessage)
                    )
                );
            }

            var result = await _employers.UpdateMyProfileAsync(userId, request, cancellationToken);
            if (!result.Succeeded || result.Profile is null)
            {
                return BadRequest(
                    ApiResponse<EmployerProfileResponse>.Fail(
                        result.Error ?? "Profile could not be updated."
                    )
                );
            }

            return Ok(ApiResponse<EmployerProfileResponse>.Ok(result.Profile, "Profile updated."));
        }
    }
}
