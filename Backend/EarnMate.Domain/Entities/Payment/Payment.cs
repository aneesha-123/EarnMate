using EarnMate.Domain.Entities.Auth;

namespace EarnMate.Domain.Entities.Payment;

/// <summary>
/// Funding obligation for exactly one student slot on a shift.
/// StudentUserId / ApplicationId stay null until hire binds the slot.
/// ApplicationId is a scalar only — dbo.ShiftApplication has no Domain entity yet.
/// </summary>
public class Payment
{
    public int Id { get; set; }

    public int ShiftId { get; set; }

    public int EmployerUserId { get; set; }

    /// <summary>Set when a student is hired into this slot; null while funding is slot-only.</summary>
    public int? StudentUserId { get; set; }

    /// <summary>
    /// Optional link to dbo.ShiftApplication.Id. No EF FK until ShiftApplication is mapped in Domain.
    /// </summary>
    public int? ApplicationId { get; set; }

    /// <summary>1-based slot index within the shift; unique with ShiftId.</summary>
    public int SlotNumber { get; set; }

    public decimal Amount { get; set; }

    public string Currency { get; set; } = "INR";

    public string Provider { get; set; } = string.Empty;

    public PaymentStatus Status { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? PaidAt { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Shift.Shift Shift { get; set; } = null!;

    public User EmployerUser { get; set; } = null!;

    public User? StudentUser { get; set; }

    public List<PaymentAttempt> Attempts { get; set; } = new();

    public List<Transfer> Transfers { get; set; } = new();

    public List<Refund> Refunds { get; set; } = new();
}
