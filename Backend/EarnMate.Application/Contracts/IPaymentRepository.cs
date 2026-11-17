using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Contracts;

public interface IPaymentRepository : IRepository<Payment>
{
    Task<Payment?> GetByShiftAndSlotAsync(
        int shiftId,
        int slotNumber,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Loads payment under UPDLOCK, ROWLOCK for refund reservation. Requires ambient transaction.
    /// </summary>
    Task<Payment?> GetByIdForUpdateAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<Payment>> ListByShiftIdAsync(
        int shiftId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Lists payments for a shift under UPDLOCK, HOLDLOCK, ROWLOCK.
    /// Must run inside an ambient database transaction (e.g. serializable publish gate).
    /// </summary>
    Task<IReadOnlyList<Payment>> ListByShiftIdForUpdateAsync(
        int shiftId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Atomically assigns StudentUserId + ApplicationId on the lowest available funded in-capacity slot.
    /// Must run inside an ambient transaction. Returns null when no slot is available.
    /// </summary>
    Task<AllocatedPaymentSlot?> TryAllocateLowestAvailableFundedSlotAsync(
        int shiftId,
        int studentsNeeded,
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Saves changes and classifies unique / concurrency failures without leaving
    /// the failed entries tracked for accidental reuse.
    /// </summary>
    Task<PaymentSaveResult> TrySaveChangesAsync(CancellationToken cancellationToken = default);
}
