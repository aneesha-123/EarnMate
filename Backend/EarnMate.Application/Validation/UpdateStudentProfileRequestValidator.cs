using EarnMate.Application.Models.DTO;
using FluentValidation;

namespace EarnMate.Application.Validation;

public class UpdateStudentProfileRequestValidator : AbstractValidator<UpdateStudentProfileRequest>
{
    public UpdateStudentProfileRequestValidator()
    {
        RuleFor(request => request.FullName).NotEmpty().MaximumLength(150);
        RuleFor(request => request.CollegeId).GreaterThan(0).WithMessage("Select a college.");
        RuleFor(request => request.CourseId).GreaterThan(0).WithMessage("Select a course.");
        RuleFor(request => request.SemesterId).GreaterThan(0).WithMessage("Select a semester.");
    }
}
