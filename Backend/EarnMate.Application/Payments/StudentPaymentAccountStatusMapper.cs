using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Payments;

/// <summary>
/// Maps verified Razorpay Route product activation_status values to EarnMate account statuses.
/// Does not invent provider statuses.
/// </summary>
public static class StudentPaymentAccountStatusMapper
{
    public static StudentPaymentAccountStatus FromProviderActivation(
        string? productActivationStatus,
        string? linkedAccountStatus
    )
    {
        var activation = (productActivationStatus ?? string.Empty).Trim().ToLowerInvariant();
        var account = (linkedAccountStatus ?? string.Empty).Trim().ToLowerInvariant();

        return activation switch
        {
            "activated" => StudentPaymentAccountStatus.Active,
            "under_review" or "requested" => StudentPaymentAccountStatus.PendingActivation,
            "needs_clarification" => StudentPaymentAccountStatus.Rejected,
            "suspended" => StudentPaymentAccountStatus.Suspended,
            _ => account switch
            {
                "activated" => StudentPaymentAccountStatus.Active,
                "verification_failed" => StudentPaymentAccountStatus.Rejected,
                "verification_pending" or "not_activated" or "created" =>
                    StudentPaymentAccountStatus.PendingActivation,
                _ => StudentPaymentAccountStatus.PendingActivation,
            },
        };
    }

    public static StudentPaymentAccountStatus FromRouteWebhookEvent(string eventType)
    {
        return eventType switch
        {
            "product.route.activated" or "account.activated" => StudentPaymentAccountStatus.Active,
            "product.route.under_review" or "account.under_review" =>
                StudentPaymentAccountStatus.PendingActivation,
            "product.route.needs_clarification" or "account.needs_clarification" =>
                StudentPaymentAccountStatus.Rejected,
            _ => StudentPaymentAccountStatus.PendingActivation,
        };
    }

    public static string? ActivationFromRouteWebhookEvent(string eventType)
    {
        return eventType switch
        {
            "product.route.activated" or "account.activated" => "activated",
            "product.route.under_review" or "account.under_review" => "under_review",
            "product.route.needs_clarification" or "account.needs_clarification" =>
                "needs_clarification",
            _ => null,
        };
    }
}
