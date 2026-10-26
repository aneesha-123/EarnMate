using AutoMapper;
using EarnMate.Application.Auth;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    private readonly IValidator<RegisterRequest> _validator;
    private readonly IValidator<LoginRequest> _loginValidator;
    private readonly IMapper _mapper;

    private readonly JwtTokenGenerator _tokens;

    public AuthController(
        IValidator<RegisterRequest> validator,
        IValidator<LoginRequest> loginValidator,
        IAuthService auth,
        IMapper mapper,
        JwtTokenGenerator tokens
    )
    {
        _validator = validator;
        _loginValidator = loginValidator;
        _auth = auth;
        _mapper = mapper;
        _tokens = tokens;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(
        RegisterRequest request,
        CancellationToken cancellationToken
    )
    {
        //throw new Exception("test failure");
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(
                ApiResponse<AuthResponseData>.Fail(
                    "Validation failed",
                    validation.Errors.Select(error => error.ErrorMessage)
                )
            );
        }

        var result = await _auth.RegisterAsync(
            request.FullName,
            request.CollegeId,
            request.CourseId,
            request.SemesterId,
            request.BusinessName,
            request.BusinessCategoryId,
            request.HubId,
            request.PanNumber,
            request.OwnerName,
            request.AcceptedTerms,
            request.Email,
            request.PhoneE164,
            request.Password,
            request.RoleMode,
            cancellationToken
        );

        if (!result.Succeeded)
        {
            return BadRequest(
                ApiResponse<AuthResponseData>.Fail(result.Error ?? "Registration failed")
            );
        }

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<AuthResponseData>.Ok(
                _mapper.Map<AuthResponseData>(result),
                "Registered successfully"
            )
        );
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        LoginRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var validation = await _loginValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(
                ApiResponse<AuthResponseData>.Fail(
                    "Validation failed",
                    validation.Errors.Select(error => error.ErrorMessage)
                )
            );
        }

        var result = await _auth.LoginAsync(
            request.Email,
            request.PhoneE164,
            request.Password,
            cancellationToken
        );

        if (!result.Succeeded)
        {
            return Unauthorized(ApiResponse<AuthResponseData>.Fail(result.Error ?? "Login failed"));
        }
        var data = _mapper.Map<AuthResponseData>(result);
        data.Token = _tokens.Create(result.UserId, result.Role);
        return Ok(ApiResponse<AuthResponseData>.Ok(data, "Login successful"));
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(
        RefreshRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await _auth.RefreshAsync(request.RefreshToken, cancellationToken);

        if (!result.Succeeded)
        {
            return Unauthorized(
                ApiResponse<AuthResponseData>.Fail(result.Error ?? "Refresh failed")
            );
        }

        var data = _mapper.Map<AuthResponseData>(result);
        data.Token = _tokens.Create(result.UserId, result.Role);

        return Ok(ApiResponse<AuthResponseData>.Ok(data, "Token refreshed"));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(
        RefreshRequest request,
        CancellationToken cancellationToken
    )
    {
        await _auth.LogoutAsync(request.RefreshToken, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { }, "Logged out"));
    }
}
