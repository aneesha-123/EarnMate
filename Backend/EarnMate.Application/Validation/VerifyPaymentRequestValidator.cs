using EarnMate.Application.Models.DTO;
using FluentValidation;

namespace EarnMate.Application.Validation;

public class VerifyPaymentRequestValidator : AbstractValidator<VerifyPaymentRequest>
{
    public VerifyPaymentRequestValidator()
    {
        RuleFor(request => request.RazorpayOrderId).NotEmpty().MaximumLength(100);
        RuleFor(request => request.RazorpayPaymentId).NotEmpty().MaximumLength(100);
        RuleFor(request => request.RazorpaySignature).NotEmpty().MaximumLength(256);
    }
}
