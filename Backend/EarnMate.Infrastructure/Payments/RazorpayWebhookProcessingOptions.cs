using EarnMate.Infrastructure.Repositories;
using Microsoft.Extensions.Options;

namespace EarnMate.Infrastructure.Payments;

/// <summary>
/// Background worker settings for Razorpay webhook processing (Phase 3B.3 Step 6).
/// Defaults keep the worker disabled until explicitly enabled per environment.
/// </summary>
public sealed class RazorpayWebhookProcessingOptions
{
    public const string SectionName = "RazorpayWebhookProcessing";

    public const int DefaultPollIntervalSeconds = 10;
    public const int DefaultBatchSize = 20;
    public const int DefaultMaxConcurrentEvents = 2;
    public const int DefaultExhaustionRecoveryIntervalMinutes = 5;

    public const int MinPollIntervalSeconds = 1;
    public const int MaxPollIntervalSeconds = 3600;
    public const int MinBatchSize = 1;
    public const int MaxBatchSize = PaymentWebhookEventRepository.ProcessableEventIdsMaxBatchSize;
    public const int MinMaxConcurrentEvents = 1;
    public const int AbsoluteMaxConcurrentEvents = 8;
    public const int MinExhaustionRecoveryIntervalMinutes = 1;
    public const int MaxExhaustionRecoveryIntervalMinutes = 1440;

    /// <summary>When false, the hosted worker must not discover or process events.</summary>
    public bool Enabled { get; set; }

    public int PollIntervalSeconds { get; set; } = DefaultPollIntervalSeconds;

    public int BatchSize { get; set; } = DefaultBatchSize;

    public int MaxConcurrentEvents { get; set; } = DefaultMaxConcurrentEvents;

    public int ExhaustionRecoveryIntervalMinutes { get; set; } =
        DefaultExhaustionRecoveryIntervalMinutes;
}

public sealed class RazorpayWebhookProcessingOptionsValidator
    : IValidateOptions<RazorpayWebhookProcessingOptions>
{
    public ValidateOptionsResult Validate(string? name, RazorpayWebhookProcessingOptions options)
    {
        var errors = new List<string>();

        if (
            options.PollIntervalSeconds < RazorpayWebhookProcessingOptions.MinPollIntervalSeconds
            || options.PollIntervalSeconds > RazorpayWebhookProcessingOptions.MaxPollIntervalSeconds
        )
        {
            errors.Add(
                $"{nameof(options.PollIntervalSeconds)} must be between {RazorpayWebhookProcessingOptions.MinPollIntervalSeconds} and {RazorpayWebhookProcessingOptions.MaxPollIntervalSeconds}."
            );
        }

        if (
            options.BatchSize < RazorpayWebhookProcessingOptions.MinBatchSize
            || options.BatchSize > RazorpayWebhookProcessingOptions.MaxBatchSize
        )
        {
            errors.Add(
                $"{nameof(options.BatchSize)} must be between {RazorpayWebhookProcessingOptions.MinBatchSize} and {RazorpayWebhookProcessingOptions.MaxBatchSize}."
            );
        }

        if (
            options.MaxConcurrentEvents < RazorpayWebhookProcessingOptions.MinMaxConcurrentEvents
            || options.MaxConcurrentEvents
                > RazorpayWebhookProcessingOptions.AbsoluteMaxConcurrentEvents
        )
        {
            errors.Add(
                $"{nameof(options.MaxConcurrentEvents)} must be between {RazorpayWebhookProcessingOptions.MinMaxConcurrentEvents} and {RazorpayWebhookProcessingOptions.AbsoluteMaxConcurrentEvents}."
            );
        }

        if (
            options.ExhaustionRecoveryIntervalMinutes
                < RazorpayWebhookProcessingOptions.MinExhaustionRecoveryIntervalMinutes
            || options.ExhaustionRecoveryIntervalMinutes
                > RazorpayWebhookProcessingOptions.MaxExhaustionRecoveryIntervalMinutes
        )
        {
            errors.Add(
                $"{nameof(options.ExhaustionRecoveryIntervalMinutes)} must be between {RazorpayWebhookProcessingOptions.MinExhaustionRecoveryIntervalMinutes} and {RazorpayWebhookProcessingOptions.MaxExhaustionRecoveryIntervalMinutes}."
            );
        }

        return errors.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(errors);
    }
}
