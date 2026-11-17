using EarnMate.Application.Contracts;
using EarnMate.Application.Payments;
using EarnMate.Infrastructure.Payments;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace EarnMate.Infrastructure.Tests.Payments;

public class RazorpayWebhookBackgroundServiceTests
{
    private readonly Mock<IPaymentWebhookEventRepository> _webhooks = new();
    private readonly Mock<IRazorpayWebhookProcessor> _processor = new();
    private readonly TestOptionsMonitor _options = new(CreateEnabledOptions());
    private readonly ControllableDelay _delay = new();
    private readonly ServiceProvider _serviceProvider;

    public RazorpayWebhookBackgroundServiceTests()
    {
        _webhooks
            .Setup(w =>
                w.TryMarkExhaustedEventsAsync(null, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new WebhookExhaustionRecoveryResult { RecoveredEventIds = Array.Empty<int>() }
            );
        _webhooks
            .Setup(w =>
                w.GetProcessableEventIdsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Array.Empty<int>());
        _processor
            .Setup(p => p.ProcessEventAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                WebhookProcessingResult.Create(WebhookProcessingOutcome.NoEventAvailable)
            );

        _serviceProvider = BuildServiceProvider();
    }

    private ServiceProvider BuildServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddScoped<IPaymentWebhookEventRepository>(_ => _webhooks.Object);
        services.AddScoped<IRazorpayWebhookProcessor>(_ => _processor.Object);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task DisabledWorker_PerformsNoDiscovery()
    {
        _options.CurrentValue = CreateEnabledOptions(enabled: false);
        var engine = CreateEngine();

        await engine.RunCycleAsync(CancellationToken.None, DateTimeOffset.UtcNow);

        _webhooks.Verify(
            w =>
                w.GetProcessableEventIdsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        _webhooks.Verify(
            w => w.TryMarkExhaustedEventsAsync(It.IsAny<int?>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        _processor.Verify(
            p => p.ProcessEventAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task EnabledWorker_DiscoversCandidates()
    {
        _webhooks
            .Setup(w => w.GetProcessableEventIdsAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { 11, 12 });

        var engine = CreateEngine();
        await engine.RunCycleAsync(CancellationToken.None, DateTimeOffset.UtcNow);

        Assert.Equal(1, engine.DiscoveryCalls);
        _webhooks.Verify(
            w => w.GetProcessableEventIdsAsync(20, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task CandidateIds_ArePassedToProcessEventAsync()
    {
        _webhooks
            .Setup(w =>
                w.GetProcessableEventIdsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new[] { 101, 202 });

        var engine = CreateEngine();
        await engine.RunCycleAsync(CancellationToken.None, DateTimeOffset.UtcNow);

        _processor.Verify(
            p => p.ProcessEventAsync(101, It.IsAny<CancellationToken>()),
            Times.Once
        );
        _processor.Verify(
            p => p.ProcessEventAsync(202, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task Worker_RespectsConfiguredBatchSize()
    {
        _options.CurrentValue = CreateEnabledOptions(batchSize: 7);
        _webhooks
            .Setup(w => w.GetProcessableEventIdsAsync(7, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<int>());

        await CreateEngine().RunCycleAsync(CancellationToken.None, DateTimeOffset.UtcNow);

        _webhooks.Verify(
            w => w.GetProcessableEventIdsAsync(7, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task Worker_RespectsMaximumConcurrency()
    {
        _options.CurrentValue = CreateEnabledOptions(maxConcurrent: 2);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = 0;
        var maxSeen = 0;

        _webhooks
            .Setup(w =>
                w.GetProcessableEventIdsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new[] { 1, 2, 3, 4 });
        _processor
            .Setup(p => p.ProcessEventAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(async (int _, CancellationToken ct) =>
            {
                var now = Interlocked.Increment(ref entered);
                int snapshot;
                do
                {
                    snapshot = maxSeen;
                    if (now <= snapshot)
                    {
                        break;
                    }
                } while (Interlocked.CompareExchange(ref maxSeen, now, snapshot) != snapshot);

                await gate.Task.WaitAsync(ct);
                Interlocked.Decrement(ref entered);
                return WebhookProcessingResult.Create(WebhookProcessingOutcome.CompletedProcessed);
            });

        var engine = CreateEngine();
        var run = engine.RunCycleAsync(CancellationToken.None, DateTimeOffset.UtcNow);

        await WaitUntilAsync(() => Volatile.Read(ref entered) >= 2, TimeSpan.FromSeconds(2));
        await Task.Delay(50);
        Assert.True(Volatile.Read(ref maxSeen) <= 2);
        Assert.True(engine.MaxObservedConcurrency <= 2);

        gate.SetResult();
        await run;
    }

    [Fact]
    public async Task Worker_DoesNotOverlapPollingBatches()
    {
        var discoverDuringProcess = 0;
        var processing = 0;
        _webhooks
            .Setup(w =>
                w.GetProcessableEventIdsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(() =>
            {
                if (Volatile.Read(ref processing) > 0)
                {
                    Interlocked.Increment(ref discoverDuringProcess);
                }

                return new[] { 1, 2 };
            });
        _processor
            .Setup(p => p.ProcessEventAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(async (int _, CancellationToken ct) =>
            {
                Interlocked.Increment(ref processing);
                await Task.Delay(30, ct);
                Interlocked.Decrement(ref processing);
                return WebhookProcessingResult.Create(WebhookProcessingOutcome.CompletedProcessed);
            });

        var engine = CreateEngine();
        await engine.RunCycleAsync(CancellationToken.None, DateTimeOffset.UtcNow);
        await engine.RunCycleAsync(CancellationToken.None, DateTimeOffset.UtcNow);

        Assert.Equal(0, discoverDuringProcess);
        Assert.Equal(2, engine.DiscoveryCalls);
    }

    [Fact]
    public async Task UnexpectedProcessingException_DoesNotTerminateWorker()
    {
        _webhooks
            .Setup(w =>
                w.GetProcessableEventIdsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new[] { 1, 2 });
        _processor
            .Setup(p => p.ProcessEventAsync(1, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));
        _processor
            .Setup(p => p.ProcessEventAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                WebhookProcessingResult.Create(WebhookProcessingOutcome.CompletedProcessed)
            );

        var engine = CreateEngine();
        await engine.RunCycleAsync(CancellationToken.None, DateTimeOffset.UtcNow);

        _processor.Verify(p => p.ProcessEventAsync(2, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HostCancellation_StopsDiscovery_InBackgroundService()
    {
        _options.CurrentValue = CreateEnabledOptions(enabled: true, pollSeconds: 60);
        using var cts = new CancellationTokenSource();
        var service = CreateBackgroundService();

        var running = service.StartAsync(cts.Token);
        await WaitUntilAsync(() => _delay.WaitCount > 0, TimeSpan.FromSeconds(2));
        await cts.CancelAsync();
        await service.StopAsync(CancellationToken.None);
        await running;

        // Disabled path not used; enabled cycle may have run once before delay.
        // After cancel, no further delay waits should be accepted.
        var waitsAfterCancel = _delay.WaitCount;
        await Task.Delay(20);
        Assert.Equal(waitsAfterCancel, _delay.WaitCount);
    }

    [Fact]
    public async Task Cancellation_IsPropagatedToProcessing()
    {
        using var cts = new CancellationTokenSource();
        var sawCancel = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _webhooks
            .Setup(w =>
                w.GetProcessableEventIdsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new[] { 9 });
        _processor
            .Setup(p => p.ProcessEventAsync(9, It.IsAny<CancellationToken>()))
            .Returns(async (int _, CancellationToken ct) =>
            {
                sawCancel.TrySetResult();
                await Task.Delay(Timeout.Infinite, ct);
                return WebhookProcessingResult.Create(WebhookProcessingOutcome.CompletedProcessed);
            });

        var engine = CreateEngine();
        var run = engine.RunCycleAsync(cts.Token, DateTimeOffset.UtcNow);
        await sawCancel.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
    }

    [Fact]
    public async Task ExhaustionRecovery_RunsAtConfiguredInterval()
    {
        _options.CurrentValue = CreateEnabledOptions(recoveryMinutes: 5);
        var engine = CreateEngine();
        var t0 = DateTimeOffset.Parse("2026-01-01T00:00:00Z");

        await engine.RunCycleAsync(CancellationToken.None, t0);
        await engine.RunCycleAsync(CancellationToken.None, t0.AddMinutes(4));
        Assert.Equal(1, engine.ExhaustionRecoveryCalls);

        await engine.RunCycleAsync(CancellationToken.None, t0.AddMinutes(5));
        Assert.Equal(2, engine.ExhaustionRecoveryCalls);
    }

    [Fact]
    public async Task ExhaustionRecovery_IsNotCalledOnEveryPoll()
    {
        _options.CurrentValue = CreateEnabledOptions(recoveryMinutes: 30);
        var engine = CreateEngine();
        var t0 = DateTimeOffset.UtcNow;

        await engine.RunCycleAsync(CancellationToken.None, t0);
        await engine.RunCycleAsync(CancellationToken.None, t0.AddMinutes(1));
        await engine.RunCycleAsync(CancellationToken.None, t0.AddMinutes(2));

        Assert.Equal(1, engine.ExhaustionRecoveryCalls);
        Assert.Equal(3, engine.DiscoveryCalls);
    }

    [Fact]
    public async Task ExhaustionRecoveryFailure_DoesNotTerminateWorker()
    {
        _webhooks
            .Setup(w =>
                w.TryMarkExhaustedEventsAsync(null, It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new InvalidOperationException("recovery failed"));
        _webhooks
            .Setup(w =>
                w.GetProcessableEventIdsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new[] { 5 });

        var engine = CreateEngine();
        await engine.RunCycleAsync(CancellationToken.None, DateTimeOffset.UtcNow);

        _processor.Verify(p => p.ProcessEventAsync(5, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task NoCandidates_CausesControlledPollingDelay_InBackgroundService()
    {
        _options.CurrentValue = CreateEnabledOptions(pollSeconds: 3);
        _webhooks
            .Setup(w =>
                w.GetProcessableEventIdsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Array.Empty<int>());

        using var cts = new CancellationTokenSource();
        var service = CreateBackgroundService();
        var running = service.StartAsync(cts.Token);

        await WaitUntilAsync(() => _delay.WaitCount >= 1, TimeSpan.FromSeconds(2));
        Assert.Equal(TimeSpan.FromSeconds(3), _delay.LastDelay);

        await cts.CancelAsync();
        await service.StopAsync(CancellationToken.None);
        await running;
    }

    [Fact]
    public void InvalidConfiguration_IsRejected()
    {
        var validator = new RazorpayWebhookProcessingOptionsValidator();

        var badPoll = validator.Validate(
            null,
            new RazorpayWebhookProcessingOptions { PollIntervalSeconds = 0 }
        );
        Assert.True(badPoll.Failed);

        var badBatch = validator.Validate(
            null,
            new RazorpayWebhookProcessingOptions { BatchSize = 101 }
        );
        Assert.True(badBatch.Failed);

        var badConcurrency = validator.Validate(
            null,
            new RazorpayWebhookProcessingOptions { MaxConcurrentEvents = 0 }
        );
        Assert.True(badConcurrency.Failed);

        var badRecovery = validator.Validate(
            null,
            new RazorpayWebhookProcessingOptions { ExhaustionRecoveryIntervalMinutes = 0 }
        );
        Assert.True(badRecovery.Failed);

        var ok = validator.Validate(null, CreateEnabledOptions());
        Assert.False(ok.Failed);
    }

    [Fact]
    public async Task Worker_DoesNotProcessCandidates_WhenDisabled()
    {
        _options.CurrentValue = CreateEnabledOptions(enabled: false);
        _webhooks
            .Setup(w =>
                w.GetProcessableEventIdsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new[] { 1 });

        using var cts = new CancellationTokenSource();
        var service = CreateBackgroundService();
        var running = service.StartAsync(cts.Token);
        await WaitUntilAsync(() => _delay.WaitCount >= 1, TimeSpan.FromSeconds(2));
        await cts.CancelAsync();
        await service.StopAsync(CancellationToken.None);
        await running;

        _processor.Verify(
            p => p.ProcessEventAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        _webhooks.Verify(
            w =>
                w.GetProcessableEventIdsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task NoUnboundedTaskCreation_ConcurrencyCapped()
    {
        _options.CurrentValue = CreateEnabledOptions(maxConcurrent: 2, batchSize: 50);
        _webhooks
            .Setup(w =>
                w.GetProcessableEventIdsAsync(50, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Enumerable.Range(1, 20).ToArray());

        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var inFlight = 0;
        var peak = 0;
        _processor
            .Setup(p => p.ProcessEventAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(async (int _, CancellationToken ct) =>
            {
                var n = Interlocked.Increment(ref inFlight);
                int snap;
                do
                {
                    snap = peak;
                    if (n <= snap)
                    {
                        break;
                    }
                } while (Interlocked.CompareExchange(ref peak, n, snap) != snap);

                await hold.Task.WaitAsync(ct);
                Interlocked.Decrement(ref inFlight);
                return WebhookProcessingResult.Create(WebhookProcessingOutcome.CompletedProcessed);
            });

        var engine = CreateEngine();
        var run = engine.RunCycleAsync(CancellationToken.None, DateTimeOffset.UtcNow);
        await WaitUntilAsync(() => Volatile.Read(ref peak) >= 2, TimeSpan.FromSeconds(2));
        await Task.Delay(30);
        Assert.Equal(2, Volatile.Read(ref peak));
        Assert.True(engine.MaxObservedConcurrency <= 2);

        hold.SetResult();
        await run;
        Assert.Equal(20, engine.ProcessInvocations);
    }

    private RazorpayWebhookWorkerEngine CreateEngine() =>
        new(
            _serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            _options,
            NullLogger<RazorpayWebhookWorkerEngine>.Instance
        );

    private RazorpayWebhookBackgroundService CreateBackgroundService()
    {
        var loggerFactory = LoggerFactory.Create(builder => { });
        return new RazorpayWebhookBackgroundService(
            _serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            _options,
            _delay,
            TimeProvider.System,
            loggerFactory,
            NullLogger<RazorpayWebhookBackgroundService>.Instance
        );
    }

    private static RazorpayWebhookProcessingOptions CreateEnabledOptions(
        bool enabled = true,
        int pollSeconds = 10,
        int batchSize = 20,
        int maxConcurrent = 2,
        int recoveryMinutes = 5
    ) =>
        new()
        {
            Enabled = enabled,
            PollIntervalSeconds = pollSeconds,
            BatchSize = batchSize,
            MaxConcurrentEvents = maxConcurrent,
            ExhaustionRecoveryIntervalMinutes = recoveryMinutes,
        };

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var start = DateTime.UtcNow;
        while (!condition())
        {
            if (DateTime.UtcNow - start > timeout)
            {
                throw new TimeoutException("Condition was not met in time.");
            }

            await Task.Delay(10);
        }
    }

    private sealed class TestOptionsMonitor : IOptionsMonitor<RazorpayWebhookProcessingOptions>
    {
        public TestOptionsMonitor(RazorpayWebhookProcessingOptions current) =>
            CurrentValue = current;

        public RazorpayWebhookProcessingOptions CurrentValue { get; set; }

        public RazorpayWebhookProcessingOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(
            Action<RazorpayWebhookProcessingOptions, string?> listener
        ) => null;
    }

    private sealed class ControllableDelay : IRazorpayWebhookWorkerDelay
    {
        private int _waitCount;

        public int WaitCount => Volatile.Read(ref _waitCount);

        public TimeSpan? LastDelay { get; private set; }

        public async Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            LastDelay = delay;
            Interlocked.Increment(ref _waitCount);
            // Complete immediately — cancellation still observed via token registration.
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            // Park until cancelled so BackgroundService loop doesn't spin tightly.
            try
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
        }
    }
}
