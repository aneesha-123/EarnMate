using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Application.Models.DTO;
using FluentValidation;

namespace EarnMate.Application.Validation
{
    public class LoginRequestValidator : AbstractValidator<LoginRequest>
    {
        public LoginRequestValidator()
        {
            RuleFor(request => request)
                .Must(request =>
                    !string.IsNullOrWhiteSpace(request.Email)
                    || !string.IsNullOrWhiteSpace(request.PhoneE164)
                )
                .WithMessage("Email or phone is required.");

            RuleFor(request => request.Email)
                .EmailAddress()
                .When(request => !string.IsNullOrWhiteSpace(request.Email));

            RuleFor(request => request.Password).NotEmpty();
        }
    }
}
