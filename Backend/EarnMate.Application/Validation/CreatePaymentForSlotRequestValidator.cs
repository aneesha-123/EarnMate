using EarnMate.Application.Models.DTO;
using FluentValidation;

namespace EarnMate.Application.Validation;

public class CreatePaymentForSlotRequestValidator : AbstractValidator<CreatePaymentForSlotRequest>
{
    public CreatePaymentForSlotRequestValidator()
    {
        RuleFor(request => request.ShiftId).GreaterThan(0);
        RuleFor(request => request.SlotNumber).GreaterThan(0);
        RuleFor(request => request.Provider)
            .MaximumLength(50)
            .When(request => !string.IsNullOrWhiteSpace(request.Provider));
    }
}
