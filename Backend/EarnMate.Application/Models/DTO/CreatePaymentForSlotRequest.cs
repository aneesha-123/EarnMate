namespace EarnMate.Application.Models.DTO;

public class CreatePaymentForSlotRequest
{
    public int ShiftId { get; init; }

    public int SlotNumber { get; init; }

    /// <summary>Optional. Defaults to Razorpay when omitted or blank.</summary>
    public string? Provider { get; init; }
}
