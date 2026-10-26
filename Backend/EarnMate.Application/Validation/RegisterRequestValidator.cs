using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Auth;
using FluentValidation;

namespace EarnMate.Application.Validation
{
    public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
    {
        public RegisterRequestValidator()
        {
            RuleFor(request => request)
                .Must(request =>
                    !string.IsNullOrWhiteSpace(request.Email)
                    || !string.IsNullOrWhiteSpace(request.PhoneE164)
                )
                .WithMessage("Email or phone is required");

            //"If the user has provided an email, validate that it is in a valid email format."
            RuleFor(request => request.Email)
                .EmailAddress()
                .When(request => !string.IsNullOrWhiteSpace(request.Email));
            RuleFor(request => request.Password).NotEmpty().MinimumLength(8);
            RuleFor(request => request.RoleMode)
                .IsInEnum()
                .Must(mode => mode != RoleModeEnum.Admin)
                .WithMessage("Admin accounts cannot self-register.");
            When(
                request => request.RoleMode == RoleModeEnum.Student,
                () =>
                {
                    RuleFor(request => request.FullName).NotEmpty().MaximumLength(150);
                    RuleFor(request => request.CollegeId).GreaterThan(0);
                    RuleFor(request => request.CourseId).GreaterThan(0);
                    RuleFor(request => request.SemesterId).GreaterThan(0);
                }
            );

            When(
                request => request.RoleMode == RoleModeEnum.Employer,
                () =>
                {
                    RuleFor(request => request.BusinessName).NotEmpty().MaximumLength(150);
                    RuleFor(request => request.OwnerName).NotEmpty().MaximumLength(150);
                    RuleFor(request => request.BusinessCategoryId).GreaterThan(0);
                    RuleFor(request => request.HubId).GreaterThan(0);
                    RuleFor(request => request.PanNumber)
                        .Matches(@"^\d{9}$")
                        .WithMessage("PAN must be 9 digits.");
                    RuleFor(request => request.AcceptedTerms)
                        .Equal(true)
                        .WithMessage("Accept the labor terms to register.");
                }
            );
        }
    }
}
