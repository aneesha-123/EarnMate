using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Models.DTO;

public class PaymentResponse
{
    public int Id { get; init; }
    public int ShiftId { get; init; }
    public int EmployerUserId { get; init; }
    public int? StudentUserId { get; init; }
    public int? ApplicationId { get; init; }
    public int SlotNumber { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "INR";
    public string Provider { get; init; } = string.Empty;
    public PaymentStatus Status { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
    public DateTime? PaidAt { get; init; }
}
