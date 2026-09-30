using EarnMate.Application.Auth;
using EarnMate.Application.Models;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers
{

    [ApiController]
    [Route("api/v1/auth")]
    public class AuthController : Controller
    {
        private readonly IAuthService _auth;
        private readonly IValidator<RegisterRequest> _validator;

        public AuthController(IValidator<RegisterRequest> validator,IAuthService auth)
        {
            _validator = validator;
            _auth = auth;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register (RegisterRequest request,CancellationToken cancellationToken)
        {
            var validation = await _validator.ValidateAsync(request, cancellationToken);
            if(!validation.IsValid)
            {
                return BadRequest(validation.Errors.Select(error => error.ErrorMessage));
            }

            var result = await _auth.RegisterAsync(
                request.Email,
                request.PhoneE164,
                request.Password,
                request.RoleMode,
                cancellationToken);

            if(!result.Succeeded)
            {
                return BadRequest(result.Error);
            }

            return StatusCode(StatusCodes.Status201Created, new { userId = result.UserId });
        }
    }
}
