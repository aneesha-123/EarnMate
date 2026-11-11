using Asp.Versioning;
using EarnMate.Application.Auth;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    private readonly IValidator<RegisterRequest> _validator;
    private readonly IValidator<LoginRequest> _loginValidator;
    private readonly IValidator<ForgotPasswordRequest> _forgotPasswordValidator;
    private readonly IValidator<ResendResetCodeRequest> _resendResetCodeValidator;
    private readonly IValidator<VerifyResetCodeRequest> _verifyResetCodeValidator;
    private readonly IValidator<ResetPasswordRequest> _resetPasswordValidator;
    private readonly JwtTokenGenerator _tokens;

    public AuthController(
        IValidator<RegisterRequest> validator,
        IValidator<LoginRequest> loginValidator,
        IValidator<ForgotPasswordRequest> forgotPasswordValidator,
        IValidator<ResendResetCodeRequest> resendResetCodeValidator,
        IValidator<VerifyResetCodeRequest> verifyResetCodeValidator,
        IValidator<ResetPasswordRequest> resetPasswordValidator,
        IAuthService auth,
        JwtTokenGenerator tokens
    )
    {
        _validator = validator;
        _loginValidator = loginValidator;
        _forgotPasswordValidator = forgotPasswordValidator;
        _resendResetCodeValidator = resendResetCodeValidator;
        _verifyResetCodeValidator = verifyResetCodeValidator;
        _resetPasswordValidator = resetPasswordValidator;
        _auth = auth;
        _tokens = tokens;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(
        RegisterRequest request,
        CancellationToken cancellationToken
    )
    {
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

        if (!result.Succeeded || result.Data is null)
        {
            return BadRequest(
                ApiResponse<AuthResponseData>.Fail(result.Error ?? "Registration failed")
            );
        }

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<AuthResponseData>.Ok(result.Data, "Registered successfully")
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

        if (!result.Succeeded || result.Data is null)
        {
            return Unauthorized(ApiResponse<AuthResponseData>.Fail(result.Error ?? "Login failed"));
        }

        var data = result.Data;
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

        if (!result.Succeeded || result.Data is null)
        {
            return Unauthorized(
                ApiResponse<AuthResponseData>.Fail(result.Error ?? "Refresh failed")
            );
        }

        var data = result.Data;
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

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken
    )
    {
        var validation = await _forgotPasswordValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(
                ApiResponse<object>.Fail(
                    "Validation failed",
                    validation.Errors.Select(error => error.ErrorMessage)
                )
            );
        }

        var result = await _auth.ForgotPasswordAsync(request.Contact, cancellationToken);
        if (!result.Succeeded)
        {
            return BadRequest(
                ApiResponse<object>.Fail(
                    result.Error ?? "No account found with this email or phone number."
                )
            );
        }

        return Ok(
            ApiResponse<object>.Ok(
                new { },
                "If an account exists for that email, a reset code was sent."
            )
        );
    }

    [HttpPost("resend-reset-code")]
    [HttpPost("resend-reset-otp")]
    public async Task<IActionResult> ResendResetCode(
        ResendResetCodeRequest request,
        CancellationToken cancellationToken
    )
    {
        var validation = await _resendResetCodeValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(
                ApiResponse<object>.Fail(
                    "Validation failed",
                    validation.Errors.Select(error => error.ErrorMessage)
                )
            );
        }

        var result = await _auth.ResendResetCodeAsync(request.Contact, cancellationToken);
        if (!result.Succeeded)
        {
            return BadRequest(
                ApiResponse<object>.Fail(result.Error ?? "Code could not be resent.")
            );
        }

        return Ok(
            ApiResponse<object>.Ok(
                new { },
                "If an account exists for that email, a reset code was sent."
            )
        );
    }

    [HttpPost("verify-reset-code")]
    [HttpPost("verify-reset-otp")]
    public async Task<IActionResult> VerifyResetCode(
        VerifyResetCodeRequest request,
        CancellationToken cancellationToken
    )
    {
        var validation = await _verifyResetCodeValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(
                ApiResponse<object>.Fail(
                    "Validation failed",
                    validation.Errors.Select(error => error.ErrorMessage)
                )
            );
        }

        var result = await _auth.VerifyResetCodeAsync(
            request.Contact,
            request.Code,
            cancellationToken
        );
        if (!result.Succeeded || result.ResetToken is null)
        {
            return BadRequest(ApiResponse<object>.Fail(result.Error ?? "Invalid or expired code."));
        }

        return Ok(ApiResponse<object>.Ok(new { resetToken = result.ResetToken }, "Code verified."));
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(
        ResetPasswordRequest request,
        CancellationToken cancellationToken
    )
    {
        var validation = await _resetPasswordValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(
                ApiResponse<object>.Fail(
                    "Validation failed",
                    validation.Errors.Select(error => error.ErrorMessage)
                )
            );
        }

        var result = await _auth.ResetPasswordAsync(
            request.ResetToken,
            request.Password,
            cancellationToken
        );
        if (!result.Succeeded)
        {
            return BadRequest(
                ApiResponse<object>.Fail(result.Error ?? "Password could not be reset.")
            );
        }

        return Ok(
            ApiResponse<object>.Ok(new { }, "Password updated. Sign in with the new password.")
        );
    }
}
