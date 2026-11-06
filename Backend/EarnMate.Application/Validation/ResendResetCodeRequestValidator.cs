using EarnMate.Application.Models.DTO;
using FluentValidation;

namespace EarnMate.Application.Validation;

public class ResendResetCodeRequestValidator : AbstractValidator<ResendResetCodeRequest>
{
    public ResendResetCodeRequestValidator()
    {
        RuleFor(request => request.Contact)
            .NotEmpty()
            .WithMessage("Email is required.")
            .EmailAddress()
            .WithMessage("Enter a valid email address.");
    }
}
