using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Payments;

/// <summary>
/// Hire-time allocation: lowest SlotNumber among funded, unassigned, in-capacity payments.
/// Allocation binds StudentUserId + ApplicationId only — it is not a payout or settlement.
/// </summary>
public static class PaymentSlotAllocationRules
{
    public static bool IsAvailableForAllocation(Payment payment, int studentsNeeded) =>
        payment.SlotNumber >= 1
        && payment.SlotNumber <= studentsNeeded
        && payment.Status == PaymentStatus.Funded
        && payment.PaidAt is not null
        && payment.StudentUserId is null
        && payment.ApplicationId is null;

    public static Payment? FindLowestAvailable(
        IReadOnlyList<Payment> payments,
        int studentsNeeded
    )
    {
        return payments
            .Where(payment => IsAvailableForAllocation(payment, studentsNeeded))
            .OrderBy(payment => payment.SlotNumber)
            .FirstOrDefault();
    }

    public static bool StudentOrApplicationAlreadyAllocated(
        IReadOnlyList<Payment> payments,
        int studentUserId,
        int applicationId
    ) =>
        payments.Any(payment =>
            payment.StudentUserId == studentUserId || payment.ApplicationId == applicationId
        );

    public static int CountAvailable(
        IReadOnlyList<Payment> payments,
        int studentsNeeded
    ) => payments.Count(payment => IsAvailableForAllocation(payment, studentsNeeded));
}
