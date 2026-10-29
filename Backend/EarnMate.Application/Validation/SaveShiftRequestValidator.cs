using EarnMate.Application.Models.DTO;
using FluentValidation;

namespace EarnMate.Application.Validation;

public class SaveShiftRequestValidator : AbstractValidator<SaveShiftRequest>
{
    public SaveShiftRequestValidator()
    {
        RuleFor(request => request.StudentsNeeded).GreaterThan(0);
        RuleFor(request => request.FloorStation).NotEmpty().MaximumLength(200);
        RuleFor(request => request.EndsAt).GreaterThan(request => request.StartsAt);
        RuleFor(request => request.HourlyRateId).GreaterThan(0);
        RuleFor(request => request.RadiusKm).GreaterThan(0).LessThanOrEqualTo(50);
        RuleFor(request => request.SkillIds).NotEmpty();
        RuleForEach(request => request.SkillIds).GreaterThan(0);

        RuleFor(request => request.CustomRoleName)
            .NotEmpty()
            .MaximumLength(200)
            .When(request => request.ShiftRoleId is null or <= 0);

        RuleFor(request => request.CustomRoleName)
            .Empty()
            .When(request => request.ShiftRoleId is > 0)
            .WithMessage("Choose a shift role or type a custom role, not both.");
    }
}
