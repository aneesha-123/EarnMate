namespace EarnMate.Application.Models.DTO;

public class VerifyPaymentRequest
{
    public string RazorpayOrderId { get; init; } = string.Empty;
    public string RazorpayPaymentId { get; init; } = string.Empty;
    public string RazorpaySignature { get; init; } = string.Empty;
}
