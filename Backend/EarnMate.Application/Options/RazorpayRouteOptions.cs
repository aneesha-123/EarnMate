using Microsoft.Extensions.Options;

namespace EarnMate.Application.Options;

/// <summary>
/// Independent gate for Razorpay Route linked-account onboarding.
/// Default disabled — Route product approval and Test Mode credentials required before enabling.
/// </summary>
public sealed class RazorpayRouteOptions
{
    public const string SectionName = "RazorpayRoute";

    /// <summary>When false, student onboarding APIs return feature-disabled without provider HTTP.</summary>
    public bool Enabled { get; set; }

    /// <summary>Official API host. Default production/Test Mode host from Razorpay docs.</summary>
    public string BaseUrl { get; set; } = "https://api.razorpay.com";

    /// <summary>HTTP timeout for Route account create/fetch.</summary>
    public int TimeoutSeconds { get; set; } = 30;
}

public sealed class RazorpayRouteOptionsValidator : IValidateOptions<RazorpayRouteOptions>
{
    public ValidateOptionsResult Validate(string? name, RazorpayRouteOptions options)
    {
        if (options.TimeoutSeconds < 5 || options.TimeoutSeconds > 120)
        {
            return ValidateOptionsResult.Fail(
                "RazorpayRoute:TimeoutSeconds must be between 5 and 120."
            );
        }

        if (
            options.Enabled
            && (
                string.IsNullOrWhiteSpace(options.BaseUrl)
                || !Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            )
        )
        {
            return ValidateOptionsResult.Fail(
                "RazorpayRoute:BaseUrl must be an absolute http(s) URL when RazorpayRoute:Enabled is true."
            );
        }

        return ValidateOptionsResult.Success;
    }
}
