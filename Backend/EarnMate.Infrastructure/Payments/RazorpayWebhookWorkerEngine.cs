using EarnMate.Application.Contracts;
using EarnMate.Application.Payments;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EarnMate.Infrastructure.Payments;

/// <summary>
/// One poll cycle: optional exhaustion recovery, candidate discovery, bounded ProcessEventAsync.
/// Does not own payment funding — only invokes <see cref="IRazorpayWebhookProcessor"/>.
/// Polling batches never overlap: discovery completes, then the batch is processed, then the cycle returns.
/// </summary>
public sealed class RazorpayWebhookWorkerEngine
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<RazorpayWebhookProcessingOptions> _options;
    private readonly ILogger<RazorpayWebhookWorkerEngine> _logger;
    private readonly object _recoveryGate = new();
    private DateTimeOffset? _lastExhaustionRecoveryUtc;
    private int _active;
    private int _maxObserved;

    // Test observability
    internal int DiscoveryCalls { get; private set; }
    internal int ExhaustionRecoveryCalls { get; private set; }
    internal int MaxObservedConcurrency => Volatile.Read(ref _maxObserved);
    private int _processInvocations;

    internal int ProcessInvocations => Volatile.Read(ref _processInvocations);

    public RazorpayWebhookWorkerEngine(
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<RazorpayWebhookProcessingOptions> options,
        ILogger<RazorpayWebhookWorkerEngine> logger
    )
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    /// <summary>
    /// Runs one worker cycle when enabled. No-op when disabled.
    /// </summary>
    public async Task RunCycleAsync(CancellationToken cancellationToken, DateTimeOffset utcNow)
    {
        var options = _options.CurrentValue;
        if (!options.Enabled)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        await MaybeRunExhaustionRecoveryAsync(options, utcNow, cancellationToken);
        await ProcessCandidateBatchAsync(options, cancellationToken);
    }

    private async Task MaybeRunExhaustionRecoveryAsync(
        RazorpayWebhookProcessingOptions options,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken
    )
    {
        var interval = TimeSpan.FromMinutes(options.ExhaustionRecoveryIntervalMinutes);
        bool due;
        lock (_recoveryGate)
        {
            due =
                _lastExhaustionRecoveryUtc is null
                || utcNow - _lastExhaustionRecoveryUtc.Value >= interval;
            if (due)
            {
                _lastExhaustionRecoveryUtc = utcNow;
            }
        }

        if (!due)
        {
            return;
        }

        try
        {
            await ExecuteExhaustionRecoveryAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Webhook exhaustion recovery failed. ExceptionType {ExceptionType}",
                ex.GetType().Name
            );
        }
    }

    private async Task ExecuteExhaustionRecoveryAsync(CancellationToken cancellationToken)
    {
        ExhaustionRecoveryCalls++;
        using var scope = _scopeFactory.CreateScope();
        var webhooks = scope.ServiceProvider.GetRequiredService<IPaymentWebhookEventRepository>();
        var result = await webhooks.TryMarkExhaustedEventsAsync(
            eventId: null,
            cancellationToken
        );

        _logger.LogInformation(
            "Webhook exhaustion recovery completed. RecoveredCount {RecoveredCount}",
            result.RecoveredCount
        );
    }

    private async Task ProcessCandidateBatchAsync(
        RazorpayWebhookProcessingOptions options,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<int> candidates;
        using (var scope = _scopeFactory.CreateScope())
        {
            var webhooks =
                scope.ServiceProvider.GetRequiredService<IPaymentWebhookEventRepository>();
            DiscoveryCalls++;
            candidates = await webhooks.GetProcessableEventIdsAsync(
                options.BatchSize,
                cancellationToken
            );
        }

        if (candidates.Count == 0)
        {
            _logger.LogDebug("Webhook worker poll found no candidates.");
            return;
        }

        var distinctIds = candidates.Distinct().ToArray();
        var maxConcurrent = Math.Clamp(
            options.MaxConcurrentEvents,
            RazorpayWebhookProcessingOptions.MinMaxConcurrentEvents,
            RazorpayWebhookProcessingOptions.AbsoluteMaxConcurrentEvents
        );

        _logger.LogInformation(
            "Webhook worker processing batch. CandidateCount {CandidateCount} MaxConcurrentEvents {MaxConcurrentEvents} BatchSize {BatchSize}",
            distinctIds.Length,
            maxConcurrent,
            options.BatchSize
        );

        // Bounded parallelism only — MaxDegreeOfParallelism caps in-flight ProcessEventAsync calls.
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = maxConcurrent,
            CancellationToken = cancellationToken,
        };

        await Parallel.ForEachAsync(
            distinctIds,
            parallelOptions,
            async (eventId, ct) => await ProcessOneEventAsync(eventId, ct)
        );
    }

    private async Task ProcessOneEventAsync(int eventId, CancellationToken cancellationToken)
    {
        var active = Interlocked.Increment(ref _active);
        UpdateMaxObserved(active);
        Interlocked.Increment(ref _processInvocations);

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var processor = scope.ServiceProvider.GetRequiredService<IRazorpayWebhookProcessor>();
            await processor.ProcessEventAsync(eventId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Webhook worker event processing failed. EventId {EventId} ExceptionType {ExceptionType}",
                eventId,
                ex.GetType().Name
            );
        }
        finally
        {
            Interlocked.Decrement(ref _active);
        }
    }

    private void UpdateMaxObserved(int active)
    {
        int snapshot;
        do
        {
            snapshot = Volatile.Read(ref _maxObserved);
            if (active <= snapshot)
            {
                return;
            }
        } while (Interlocked.CompareExchange(ref _maxObserved, active, snapshot) != snapshot);
    }
}
