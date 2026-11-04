using EarnMate.Application.Models.DTO;
using FluentValidation;

namespace EarnMate.Application.Validation;

public class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(request => request.ResetToken).NotEmpty();
        RuleFor(request => request.Password).NotEmpty().MinimumLength(8);
        RuleFor(request => request.ConfirmPassword)
            .Equal(request => request.Password)
            .WithMessage("Passwords do not match.");
    }
}
