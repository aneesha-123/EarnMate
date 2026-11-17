using EarnMate.Application.Options;
using Microsoft.Extensions.Configuration;

namespace EarnMate.Api.Tests.Payments;

public class PaymentConfigurationSafetyTests
{
    [Fact]
    public void CommittedAppsettings_KeepPaymentFeaturesDisabled()
    {
        var path = FindCommittedAppsettings();
        Assert.True(File.Exists(path), $"appsettings.json not found near {AppContext.BaseDirectory}");

        var config = new ConfigurationBuilder().AddJsonFile(path, optional: false).Build();

        Assert.False(config.GetValue("Razorpay:Enabled", defaultValue: true));
        Assert.False(config.GetValue("RazorpayWebhookProcessing:Enabled", defaultValue: true));
        Assert.False(config.GetValue("Transfers:Enabled", defaultValue: true));
        Assert.False(config.GetValue("RazorpayRoute:Enabled", defaultValue: true));
        Assert.True(string.IsNullOrEmpty(config["Razorpay:KeySecret"]));
        Assert.True(string.IsNullOrEmpty(config["Razorpay:WebhookSecret"]));
        Assert.True(string.IsNullOrEmpty(config["Razorpay:KeyId"]));
    }

    [Fact]
    public void TransfersOptions_DefaultDisabled()
    {
        Assert.False(new TransfersOptions().Enabled);
    }

    [Fact]
    public void RazorpayRouteOptions_DefaultDisabled()
    {
        Assert.False(new RazorpayRouteOptions().Enabled);
    }

    private static string FindCommittedAppsettings()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "EarnMate.Api", "appsettings.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        return Path.Combine(AppContext.BaseDirectory, "appsettings.json");
    }
}
