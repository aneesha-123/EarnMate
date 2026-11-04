using EarnMate.Application.Models.DTO;
using FluentValidation;

namespace EarnMate.Application.Validation;

public class ResendResetCodeRequestValidator : AbstractValidator<ResendResetCodeRequest>
{
    public ResendResetCodeRequestValidator()
    {
        RuleFor(request => request.Contact)
            .NotEmpty()
            .WithMessage("Email or phone is required.")
            .Must(ContactRules.IsValidEmailOrPhone)
            .WithMessage("Enter a valid email or phone number.");
    }
}
