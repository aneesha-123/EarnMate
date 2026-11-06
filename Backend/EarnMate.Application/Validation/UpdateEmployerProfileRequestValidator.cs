using EarnMate.Application.Models.DTO;
using FluentValidation;

namespace EarnMate.Application.Validation;

public class UpdateEmployerProfileRequestValidator : AbstractValidator<UpdateEmployerProfileRequest>
{
    public UpdateEmployerProfileRequestValidator()
    {
        RuleFor(request => request.BusinessName).NotEmpty().MaximumLength(150);
        RuleFor(request => request.OwnerName).NotEmpty().MaximumLength(150);
        RuleFor(request => request.BusinessCategoryId).GreaterThan(0).WithMessage("Select a category.");
        RuleFor(request => request.HubId).GreaterThan(0).WithMessage("Select a hub.");
        RuleFor(request => request.PanNumber)
            .Matches(@"^\d{9}$")
            .WithMessage("PAN must be 9 digits.");
        RuleFor(request => request)
            .Must(request =>
                !string.IsNullOrWhiteSpace(request.Email) || !string.IsNullOrWhiteSpace(request.Phone)
            )
            .WithMessage("Email or phone is required.");
        RuleFor(request => request.Email)
            .EmailAddress()
            .When(request => !string.IsNullOrWhiteSpace(request.Email))
            .WithMessage("Enter a valid email or phone number.");
        RuleFor(request => request.Phone)
            .Must(phone => ContactRules.IsValidEmailOrPhone(phone))
            .When(request => !string.IsNullOrWhiteSpace(request.Phone))
            .WithMessage("Enter a valid email or phone number.");
    }
}
