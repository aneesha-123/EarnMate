using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Shifts;

/// <summary>
/// Publish gate: every required slot 1..StudentsNeeded must have a Funded payment with PaidAt.
/// </summary>
public static class ShiftPublishFundingRules
{
    public const string UnfundedMessage =
        "Cannot publish this shift. All student slots must have funded payments.";

    public static bool IsQualifyingFundedPayment(Payment payment, int studentsNeeded) =>
        payment.SlotNumber >= 1
        && payment.SlotNumber <= studentsNeeded
        && payment.Status == PaymentStatus.Funded
        && payment.PaidAt is not null;

    /// <summary>
    /// Returns required slot numbers that lack a qualifying funded payment.
    /// Out-of-capacity payments (SlotNumber &gt; studentsNeeded) never satisfy a required slot.
    /// </summary>
    public static IReadOnlyList<int> FindUnfundedSlots(
        int studentsNeeded,
        IReadOnlyList<Payment> payments
    )
    {
        if (studentsNeeded <= 0)
        {
            return Array.Empty<int>();
        }

        var fundedRequiredSlots = new HashSet<int>();
        foreach (var payment in payments)
        {
            if (IsQualifyingFundedPayment(payment, studentsNeeded))
            {
                fundedRequiredSlots.Add(payment.SlotNumber);
            }
        }

        var unfunded = new List<int>(studentsNeeded);
        for (var slot = 1; slot <= studentsNeeded; slot++)
        {
            if (!fundedRequiredSlots.Contains(slot))
            {
                unfunded.Add(slot);
            }
        }

        return unfunded;
    }
}
