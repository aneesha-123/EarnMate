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

    public AuthController(
        IValidator<RegisterRequest> validator,
        IValidator<LoginRequest> loginValidator,
        IAuthService auth
        , IMapper mapper)
    {
        _validator = validator;
        _loginValidator = loginValidator;
        _auth = auth;
        _mapper = mapper;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        //throw new Exception("test failure");
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<AuthResponseData>.Fail(
                "Validation failed",
                validation.Errors.Select(error => error.ErrorMessage)));
        }

        var result = await _auth.RegisterAsync(
            request.Email,
            request.PhoneE164,
            request.Password,
            request.RoleMode,
            cancellationToken);

        if (!result.Succeeded)
        {
            return BadRequest(ApiResponse<AuthResponseData>.Fail(result.Error ?? "Registration failed"));
        }

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<AuthResponseData>.Ok(
                _mapper.Map<AuthResponseData>(result),
                "Registered successfully"));
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _loginValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<AuthResponseData>.Fail(
                "Validation failed",
                validation.Errors.Select(error => error.ErrorMessage)));
        }

        var result = await _auth.LoginAsync(
            request.Email,
            request.PhoneE164,
            request.Password,
            cancellationToken);

        if (!result.Succeeded)
        {
            return Unauthorized(ApiResponse<AuthResponseData>.Fail(result.Error ?? "Login failed"));
        }

        return Ok(ApiResponse<AuthResponseData>.Ok(
            _mapper.Map<AuthResponseData>(result),
            "Login successful"));
    }
}
