using EarnMate.Infrastructure.Payments;
using Microsoft.Extensions.Options;

namespace EarnMate.Infrastructure.Tests.Payments;

public class RazorpayOptionsValidatorTests
{
    private readonly RazorpayOptionsValidator _sut = new();

    [Fact]
    public void Disabled_AllowsEmptySecrets()
    {
        var result = _sut.Validate(
            null,
            new RazorpayOptions
            {
                Enabled = false,
                KeyId = "",
                KeySecret = "",
                WebhookSecret = "",
            }
        );

        Assert.False(result.Failed);
    }

    [Fact]
    public void Enabled_RequiresAllSecrets()
    {
        var result = _sut.Validate(
            null,
            new RazorpayOptions
            {
                Enabled = true,
                KeyId = "",
                KeySecret = "",
                WebhookSecret = "",
            }
        );

        Assert.True(result.Failed);
    }

    [Fact]
    public void Enabled_RejectsWebhookSecretEqualToKeySecret()
    {
        var result = _sut.Validate(
            null,
            new RazorpayOptions
            {
                Enabled = true,
                KeyId = "rzp_test_1",
                KeySecret = "same-secret",
                WebhookSecret = "same-secret",
            }
        );

        Assert.True(result.Failed);
    }

    [Fact]
    public void Enabled_AcceptsDistinctSecrets()
    {
        var result = _sut.Validate(
            null,
            new RazorpayOptions
            {
                Enabled = true,
                KeyId = "rzp_test_1",
                KeySecret = "key-secret",
                WebhookSecret = "webhook-secret",
            }
        );

        Assert.False(result.Failed);
    }
}
