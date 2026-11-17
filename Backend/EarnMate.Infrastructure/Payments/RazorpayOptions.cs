using Microsoft.Extensions.Options;

namespace EarnMate.Infrastructure.Payments;

public class RazorpayOptions
{
    public const string SectionName = "Razorpay";

    public string KeyId { get; set; } = string.Empty;

    public string KeySecret { get; set; } = string.Empty;

    /// <summary>
    /// Dashboard webhook secret (HMAC). Distinct from KeySecret.
    /// Bind via Razorpay__WebhookSecret — never commit a real value.
    /// </summary>
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>
    /// When false, checkout/verify return configuration errors instead of calling Razorpay.
    /// Default false so empty committed appsettings cannot accidentally treat the provider as live.
    /// </summary>
    public bool Enabled { get; set; }
}

/// <summary>
/// When <see cref="RazorpayOptions.Enabled"/> is true, KeyId, KeySecret, and WebhookSecret are required.
/// Missing WebhookSecret must not silently skip signature verification (ingress throws / returns 503).
/// </summary>
public sealed class RazorpayOptionsValidator : IValidateOptions<RazorpayOptions>
{
    public ValidateOptionsResult Validate(string? name, RazorpayOptions options)
    {
        if (!options.Enabled)
        {
            return ValidateOptionsResult.Success;
        }

        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(options.KeyId))
        {
            errors.Add("Razorpay:KeyId is required when Razorpay:Enabled is true (set Razorpay__KeyId).");
        }

        if (string.IsNullOrWhiteSpace(options.KeySecret))
        {
            errors.Add(
                "Razorpay:KeySecret is required when Razorpay:Enabled is true (set Razorpay__KeySecret)."
            );
        }

        if (string.IsNullOrWhiteSpace(options.WebhookSecret))
        {
            errors.Add(
                "Razorpay:WebhookSecret is required when Razorpay:Enabled is true (set Razorpay__WebhookSecret). Webhook signature verification cannot be skipped."
            );
        }
        else if (
            !string.IsNullOrWhiteSpace(options.KeySecret)
            && string.Equals(
                options.WebhookSecret.Trim(),
                options.KeySecret.Trim(),
                StringComparison.Ordinal
            )
        )
        {
            errors.Add(
                "Razorpay:WebhookSecret must be the dashboard webhook secret and must not equal KeySecret."
            );
        }

        return errors.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(errors);
    }
}
