namespace EarnMate.Application.Models.DTO;

public sealed class AllocatedPaymentSlot
{
    public int PaymentId { get; init; }
    public int SlotNumber { get; init; }
    public decimal Amount { get; init; }
}
