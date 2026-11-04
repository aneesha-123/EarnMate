using EarnMate.Application.Models.DTO;
using FluentValidation;

namespace EarnMate.Application.Validation;

public class VerifyResetCodeRequestValidator : AbstractValidator<VerifyResetCodeRequest>
{
    public VerifyResetCodeRequestValidator()
    {
        RuleFor(request => request.Contact)
            .NotEmpty()
            .WithMessage("Email or phone is required.")
            .Must(ContactRules.IsValidEmailOrPhone)
            .WithMessage("Enter a valid email or phone number.");
        RuleFor(request => request.Code)
            .NotEmpty()
            .Matches(@"^\d{6}$")
            .WithMessage("Enter the 6-digit code.");
    }
}
