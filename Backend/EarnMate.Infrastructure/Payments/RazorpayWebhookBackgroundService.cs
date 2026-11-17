using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EarnMate.Infrastructure.Payments;

/// <summary>
/// Hosted worker that polls for webhook candidates and submits them to IRazorpayWebhookProcessor.
/// Shutdown cancels discovery/processing but does not release leases — an interrupted event may
/// remain Processing until LockedUntil expires (five-minute lease with no renewal).
/// </summary>
public sealed class RazorpayWebhookBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<RazorpayWebhookProcessingOptions> _options;
    private readonly IRazorpayWebhookWorkerDelay _delay;
    private readonly TimeProvider _timeProvider;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<RazorpayWebhookBackgroundService> _logger;

    public RazorpayWebhookBackgroundService(
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<RazorpayWebhookProcessingOptions> options,
        IRazorpayWebhookWorkerDelay delay,
        TimeProvider timeProvider,
        ILoggerFactory loggerFactory,
        ILogger<RazorpayWebhookBackgroundService> logger
    )
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _delay = delay;
        _timeProvider = timeProvider;
        _loggerFactory = loggerFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var engine = new RazorpayWebhookWorkerEngine(
            _scopeFactory,
            _options,
            _loggerFactory.CreateLogger<RazorpayWebhookWorkerEngine>()
        );

        _logger.LogInformation(
            "Razorpay webhook background service started. Enabled {Enabled}",
            _options.CurrentValue.Enabled
        );

        // Interrupted Processing rows are reclaimed only after lease expiry — cancellation does not release leases.
        while (!stoppingToken.IsCancellationRequested)
        {
            var options = _options.CurrentValue;
            try
            {
                if (options.Enabled)
                {
                    await engine.RunCycleAsync(stoppingToken, _timeProvider.GetUtcNow());
                }
                else
                {
                    _logger.LogDebug(
                        "Razorpay webhook worker disabled; skipping discovery and processing."
                    );
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Defensive: engine isolates per-event failures; this catches cycle-level faults.
                _logger.LogError(
                    ex,
                    "Razorpay webhook worker cycle failed. ExceptionType {ExceptionType}",
                    ex.GetType().Name
                );
            }

            var pollSeconds = Math.Clamp(
                options.PollIntervalSeconds,
                RazorpayWebhookProcessingOptions.MinPollIntervalSeconds,
                RazorpayWebhookProcessingOptions.MaxPollIntervalSeconds
            );

            try
            {
                await _delay.DelayAsync(TimeSpan.FromSeconds(pollSeconds), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation(
            "Razorpay webhook background service stopping. In-flight work was cancelled; leases are not released by cancellation."
        );
    }
}
