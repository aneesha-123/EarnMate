using EarnMate.Application.Payments;

namespace EarnMate.Application.Tests.Payments;

/// <summary>
/// Unit tests for webhook retry / lease policy (not SQL concurrency).
/// </summary>
public class WebhookProcessingRetryPolicyTests
{
    [Fact]
    public void Policy_DocumentsMaxAttemptsAndLease()
    {
        Assert.Equal(5, WebhookProcessingRetryPolicy.MaxAttempts);
        Assert.Equal(5, WebhookProcessingRetryPolicy.LeaseMinutes);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(4, 8)]
    public void GetRetryDelayMinutes_MatchesExponentialSchedule(int attempts, int expectedMinutes)
    {
        Assert.Equal(expectedMinutes, WebhookProcessingRetryPolicy.GetRetryDelayMinutes(attempts));
        Assert.False(WebhookProcessingRetryPolicy.IsTerminalAttempt(attempts));
        Assert.Equal(
            WebhookFailureDisposition.Retryable,
            WebhookProcessingRetryPolicy.ResolveFailureDisposition(attempts)
        );
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void AttemptFiveAndAbove_ArePermanentDisposition(int attempts)
    {
        Assert.Null(WebhookProcessingRetryPolicy.GetRetryDelayMinutes(attempts));
        Assert.True(WebhookProcessingRetryPolicy.IsTerminalAttempt(attempts));
        Assert.Equal(
            WebhookFailureDisposition.Permanent,
            WebhookProcessingRetryPolicy.ResolveFailureDisposition(attempts)
        );
    }

    [Fact]
    public void AttemptBoundary_FourRetryable_FivePermanent()
    {
        Assert.Equal(
            WebhookFailureDisposition.Retryable,
            WebhookProcessingRetryPolicy.ResolveFailureDisposition(4)
        );
        Assert.Equal(
            WebhookFailureDisposition.Permanent,
            WebhookProcessingRetryPolicy.ResolveFailureDisposition(5)
        );
    }

    [Fact]
    public void FailureClass_Helpers()
    {
        Assert.True(
            WebhookProcessingRetryPolicy.IsRetryableFailureClass(WebhookFailureClass.Retryable)
        );
        Assert.True(
            WebhookProcessingRetryPolicy.IsPermanentFailureClass(WebhookFailureClass.Permanent)
        );
        Assert.False(
            WebhookProcessingRetryPolicy.IsRetryableFailureClass(WebhookFailureClass.Permanent)
        );
    }
}
