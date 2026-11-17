using EarnMate.Application.Contracts;
using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EarnMate.Application.Tests.Payments;

public class RazorpayWebhookProcessorTests
{
    private const int EventId = 1001;
    private static readonly Guid ClaimToken = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    private readonly Mock<IPaymentWebhookEventRepository> _webhooks = new();
    private readonly Mock<IRazorpayWebhookEventHandler> _handler = new();
    private readonly RazorpayWebhookProcessor _sut;

    public RazorpayWebhookProcessorTests()
    {
        _sut = new RazorpayWebhookProcessor(
            _webhooks.Object,
            new RazorpayWebhookPayloadParser(),
            _handler.Object,
            NullLogger<RazorpayWebhookProcessor>.Instance
        );
    }

    [Fact]
    public async Task NoEventAvailable_WhenClaimReturnsNull()
    {
        _webhooks
            .Setup(w =>
                w.TryClaimAsync(
                    EventId,
                    WebhookProcessingRetryPolicy.LeaseMinutes,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((WebhookClaimResult?)null);

        var result = await _sut.ProcessEventAsync(EventId);

        Assert.Equal(WebhookProcessingOutcome.NoEventAvailable, result.Outcome);
        Assert.Equal(EventId, result.EventId);
        _handler.Verify(
            h =>
                h.HandleParsedAsync(
                    It.IsAny<RazorpayWebhookParseResult>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task ClaimedCaptured_IsParsedAndHandled()
    {
        SetupSuccessfulClaim(attempts: 1, eventType: "payment.captured");
        SetupWebhookRow(CapturedMinimized());
        SetupHandler(
            WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.ConfirmationSucceeded,
                "payment.captured",
                paymentId: 10,
                attemptId: 20
            )
        );
        SetupCompleteSuccess();

        var result = await _sut.ProcessEventAsync(EventId);

        Assert.Equal(WebhookProcessingOutcome.CompletedProcessed, result.Outcome);
        _handler.Verify(
            h =>
                h.HandleParsedAsync(
                    It.Is<RazorpayWebhookParseResult>(p =>
                        p.Status == RazorpayWebhookParseStatus.ValidSupportedEvent
                        && p.Payload!.EventType == "payment.captured"
                        && p.Payload.ProviderPaymentId == "pay_1"
                        && p.Payload.ProviderOrderId == "order_1"
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task ConfirmationSucceeded_CompletesAsProcessed_WithClaimToken()
    {
        SetupSuccessfulClaim(attempts: 1);
        SetupWebhookRow(CapturedMinimized());
        SetupHandler(
            WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.ConfirmationSucceeded,
                "payment.captured"
            )
        );
        SetupCompleteSuccess();

        var result = await _sut.ProcessEventAsync(EventId);

        Assert.Equal(WebhookProcessingOutcome.CompletedProcessed, result.Outcome);
        Assert.Equal(WebhookEventHandleOutcome.ConfirmationSucceeded, result.HandlerOutcome);
        _webhooks.Verify(
            w => w.TryCompleteAsync(EventId, ClaimToken, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task Authorized_LeadsToIgnoredNonFundingTerminal()
    {
        SetupSuccessfulClaim(attempts: 1, eventType: "payment.authorized");
        SetupWebhookRow(
            """{"event":"payment.authorized","payment_id":"pay_1","order_id":"order_1","entity_id":null}"""
        );
        SetupHandler(
            WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.IgnoredNonFunding,
                "payment.authorized",
                reason: "non-funding"
            )
        );
        SetupPermanentSuccess();

        var result = await _sut.ProcessEventAsync(EventId);

        Assert.Equal(WebhookProcessingOutcome.CompletedIgnored, result.Outcome);
        Assert.Equal(WebhookEventHandleOutcome.IgnoredNonFunding, result.HandlerOutcome);
        _webhooks.Verify(
            w =>
                w.TryMarkPermanentFailureAsync(
                    EventId,
                    ClaimToken,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        _webhooks.Verify(
            w =>
                w.TryCompleteAsync(
                    It.IsAny<int>(),
                    It.IsAny<Guid>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task FailedEvent_LeadsToIgnoredNonFundingTerminal()
    {
        SetupSuccessfulClaim(attempts: 1, eventType: "payment.failed");
        SetupWebhookRow(
            """{"event":"payment.failed","payment_id":"pay_1","order_id":"order_1","entity_id":null}"""
        );
        SetupHandler(
            WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.IgnoredNonFunding,
                "payment.failed"
            )
        );
        SetupPermanentSuccess();

        var result = await _sut.ProcessEventAsync(EventId);

        Assert.Equal(WebhookProcessingOutcome.CompletedIgnored, result.Outcome);
        _webhooks.Verify(
            w =>
                w.TryMarkPermanentFailureAsync(
                    EventId,
                    ClaimToken,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task UnknownEvent_IsHandledWithoutFundingCompletion()
    {
        SetupSuccessfulClaim(attempts: 1, eventType: "invoice.paid");
        SetupWebhookRow(
            """{"event":"invoice.paid","payment_id":null,"order_id":null,"entity_id":null,"refund_id":null,"transfer_id":null}"""
        );
        SetupHandler(
            WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.UnsupportedEvent,
                "invoice.paid"
            )
        );
        SetupPermanentSuccess();

        var result = await _sut.ProcessEventAsync(EventId);

        Assert.Equal(WebhookProcessingOutcome.CompletedIgnored, result.Outcome);
        Assert.Equal(WebhookEventHandleOutcome.UnsupportedEvent, result.HandlerOutcome);
        _webhooks.Verify(
            w =>
                w.TryCompleteAsync(
                    It.IsAny<int>(),
                    It.IsAny<Guid>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task MalformedPayload_FollowsPermanentFailurePolicy()
    {
        SetupSuccessfulClaim(attempts: 1);
        SetupWebhookRow("{not-json");
        SetupPermanentSuccess();

        var result = await _sut.ProcessEventAsync(EventId);

        Assert.Equal(WebhookProcessingOutcome.FailedPermanent, result.Outcome);
        Assert.Equal(WebhookEventHandleOutcome.MalformedPayload, result.HandlerOutcome);
        _handler.Verify(
            h =>
                h.HandleParsedAsync(
                    It.IsAny<RazorpayWebhookParseResult>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        _webhooks.Verify(
            w =>
                w.TryMarkPermanentFailureAsync(
                    EventId,
                    ClaimToken,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        _webhooks.Verify(
            w =>
                w.TryMarkRetryableFailureAsync(
                    It.IsAny<int>(),
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task MissingIdentifiers_ArePermanent()
    {
        SetupSuccessfulClaim(attempts: 1);
        SetupWebhookRow(CapturedMinimized());
        SetupHandler(
            WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.MissingIdentifiers,
                "payment.captured",
                reason: "missing ids"
            )
        );
        SetupPermanentSuccess();

        var result = await _sut.ProcessEventAsync(EventId);

        Assert.Equal(WebhookProcessingOutcome.FailedPermanent, result.Outcome);
        Assert.Equal(WebhookEventHandleOutcome.MissingIdentifiers, result.HandlerOutcome);
        _webhooks.Verify(
            w =>
                w.TryMarkPermanentFailureAsync(
                    EventId,
                    ClaimToken,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task AttemptNotFound_IsRetryable_WithBackoff()
    {
        SetupSuccessfulClaim(attempts: 2);
        SetupWebhookRow(CapturedMinimized());
        SetupHandler(
            WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.AttemptNotFound,
                "payment.captured"
            )
        );
        SetupRetrySuccess();

        var result = await _sut.ProcessEventAsync(EventId);

        Assert.Equal(WebhookProcessingOutcome.FailedRetryScheduled, result.Outcome);
        Assert.Equal(WebhookEventHandleOutcome.AttemptNotFound, result.HandlerOutcome);
        _webhooks.Verify(
            w =>
                w.TryMarkRetryableFailureAsync(
                    EventId,
                    ClaimToken,
                    It.IsAny<string>(),
                    2, // attempt 2 → 2 minutes
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task ConfirmationConflict_IsPermanent_NotProcessed()
    {
        SetupSuccessfulClaim(attempts: 1);
        SetupWebhookRow(CapturedMinimized());
        SetupHandler(
            WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.ConfirmationConflict,
                "payment.captured",
                reason: "conflict"
            )
        );
        SetupPermanentSuccess();

        var result = await _sut.ProcessEventAsync(EventId);

        Assert.Equal(WebhookProcessingOutcome.FailedPermanent, result.Outcome);
        Assert.Equal(WebhookEventHandleOutcome.ConfirmationConflict, result.HandlerOutcome);
        _webhooks.Verify(
            w =>
                w.TryCompleteAsync(
                    It.IsAny<int>(),
                    It.IsAny<Guid>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task RetryableException_SchedulesFailureWithBackoffPolicy()
    {
        SetupSuccessfulClaim(attempts: 1);
        SetupWebhookRow(CapturedMinimized());
        _handler
            .Setup(h =>
                h.HandleParsedAsync(
                    It.IsAny<RazorpayWebhookParseResult>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("provider timeout"));
        SetupRetrySuccess();

        var result = await _sut.ProcessEventAsync(EventId);

        Assert.Equal(WebhookProcessingOutcome.FailedRetryScheduled, result.Outcome);
        _webhooks.Verify(
            w =>
                w.TryMarkRetryableFailureAsync(
                    EventId,
                    ClaimToken,
                    It.Is<string>(r => r.Contains("InvalidOperationException", StringComparison.Ordinal)),
                    1,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task AttemptFiveFailure_IsPermanentlyTerminated()
    {
        SetupSuccessfulClaim(attempts: WebhookProcessingRetryPolicy.MaxAttempts);
        SetupWebhookRow(CapturedMinimized());
        SetupHandler(
            WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.AttemptNotFound,
                "payment.captured"
            )
        );
        SetupPermanentSuccess();

        var result = await _sut.ProcessEventAsync(EventId);

        Assert.Equal(WebhookProcessingOutcome.FailedPermanent, result.Outcome);
        Assert.True(
            WebhookProcessingRetryPolicy
                .ResolveFailureDisposition(WebhookProcessingRetryPolicy.MaxAttempts)
            == WebhookFailureDisposition.Permanent
        );
        _webhooks.Verify(
            w =>
                w.TryMarkPermanentFailureAsync(
                    EventId,
                    ClaimToken,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        _webhooks.Verify(
            w =>
                w.TryMarkRetryableFailureAsync(
                    It.IsAny<int>(),
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task LeaseToken_IsPassedToEveryCompletionAndFailureOperation()
    {
        SetupSuccessfulClaim(attempts: 1);
        SetupWebhookRow(CapturedMinimized());
        SetupHandler(
            WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.ConfirmationSucceeded,
                "payment.captured"
            )
        );
        SetupCompleteSuccess();

        await _sut.ProcessEventAsync(EventId);

        _webhooks.Verify(
            w => w.TryCompleteAsync(EventId, ClaimToken, It.IsAny<CancellationToken>()),
            Times.Once
        );

        _webhooks.Invocations.Clear();
        SetupSuccessfulClaim(attempts: 1);
        SetupWebhookRow(CapturedMinimized());
        SetupHandler(
            WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.MissingIdentifiers,
                "payment.captured"
            )
        );
        SetupPermanentSuccess();
        await _sut.ProcessEventAsync(EventId);
        _webhooks.Verify(
            w =>
                w.TryMarkPermanentFailureAsync(
                    EventId,
                    ClaimToken,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );

        _webhooks.Invocations.Clear();
        SetupSuccessfulClaim(attempts: 3);
        SetupWebhookRow(CapturedMinimized());
        SetupHandler(
            WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.PaymentNotFound,
                "payment.captured"
            )
        );
        SetupRetrySuccess();
        await _sut.ProcessEventAsync(EventId);
        _webhooks.Verify(
            w =>
                w.TryMarkRetryableFailureAsync(
                    EventId,
                    ClaimToken,
                    It.IsAny<string>(),
                    4,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task LeaseOwnershipLost_ReturnsLeaseLost()
    {
        SetupSuccessfulClaim(attempts: 1);
        SetupWebhookRow(CapturedMinimized());
        SetupHandler(
            WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.ConfirmationSucceeded,
                "payment.captured"
            )
        );
        _webhooks
            .Setup(w =>
                w.TryCompleteAsync(EventId, ClaimToken, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(WebhookLeaseUpdateResult.Rejected());

        var result = await _sut.ProcessEventAsync(EventId);

        Assert.Equal(WebhookProcessingOutcome.LeaseLost, result.Outcome);
        Assert.DoesNotContain("success", result.Reason ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CallerCancellation_IsPropagated_NotSwallowed()
    {
        SetupSuccessfulClaim(attempts: 1);
        SetupWebhookRow(CapturedMinimized());

        using var cts = new CancellationTokenSource();
        _handler
            .Setup(h =>
                h.HandleParsedAsync(
                    It.IsAny<RazorpayWebhookParseResult>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns<RazorpayWebhookParseResult, CancellationToken>(
                (_, ct) =>
                {
                    cts.Cancel();
                    ct.ThrowIfCancellationRequested();
                    return Task.FromResult(
                        WebhookEventHandleResult.Create(
                            WebhookEventHandleOutcome.ConfirmationSucceeded,
                            "payment.captured"
                        )
                    );
                }
            );

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _sut.ProcessEventAsync(EventId, cts.Token)
        );

        _webhooks.Verify(
            w =>
                w.TryMarkRetryableFailureAsync(
                    It.IsAny<int>(),
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        _webhooks.Verify(
            w =>
                w.TryMarkPermanentFailureAsync(
                    It.IsAny<int>(),
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task FailureRecordingException_IsNotSwallowed()
    {
        SetupSuccessfulClaim(attempts: 1);
        SetupWebhookRow(CapturedMinimized());
        _handler
            .Setup(h =>
                h.HandleParsedAsync(
                    It.IsAny<RazorpayWebhookParseResult>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("provider boom"));
        _webhooks
            .Setup(w =>
                w.TryMarkRetryableFailureAsync(
                    EventId,
                    ClaimToken,
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("db write failed"));

        var ex = await Assert.ThrowsAsync<AggregateException>(() =>
            _sut.ProcessEventAsync(EventId)
        );

        Assert.Equal(2, ex.InnerExceptions.Count);
        Assert.Contains(
            ex.InnerExceptions,
            e => e is InvalidOperationException { Message: "provider boom" }
        );
        Assert.Contains(
            ex.InnerExceptions,
            e => e is InvalidOperationException { Message: "db write failed" }
        );
    }

    [Fact]
    public async Task UnexpectedException_OnAttemptFive_UsesPermanentPolicy()
    {
        SetupSuccessfulClaim(attempts: WebhookProcessingRetryPolicy.MaxAttempts);
        SetupWebhookRow(CapturedMinimized());
        _handler
            .Setup(h =>
                h.HandleParsedAsync(
                    It.IsAny<RazorpayWebhookParseResult>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new TimeoutException("provider"));
        SetupPermanentSuccess();

        var result = await _sut.ProcessEventAsync(EventId);

        Assert.Equal(WebhookProcessingOutcome.FailedPermanent, result.Outcome);
        _webhooks.Verify(
            w =>
                w.TryMarkPermanentFailureAsync(
                    EventId,
                    ClaimToken,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        _webhooks.Verify(
            w =>
                w.TryMarkRetryableFailureAsync(
                    It.IsAny<int>(),
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    private void SetupSuccessfulClaim(int attempts, string eventType = "payment.captured")
    {
        _webhooks
            .Setup(w =>
                w.TryClaimAsync(
                    EventId,
                    WebhookProcessingRetryPolicy.LeaseMinutes,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new WebhookClaimResult
                {
                    EventId = EventId,
                    ClaimToken = ClaimToken,
                    ProcessingStartedAt = DateTime.UtcNow,
                    LockedUntil = DateTime.UtcNow.AddMinutes(5),
                    ProcessingAttempts = attempts,
                    EventType = eventType,
                    WasReclaim = false,
                }
            );
    }

    private void SetupWebhookRow(string? payloadMinimized)
    {
        _webhooks
            .Setup(w => w.GetByIdAsync(EventId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new PaymentWebhookEvent
                {
                    Id = EventId,
                    Provider = "Razorpay",
                    ProviderEventId = "evt_1",
                    EventType = "payment.captured",
                    ProcessingStatus = PaymentWebhookProcessingStatus.Processing,
                    SignatureVerified = true,
                    PayloadMinimized = payloadMinimized,
                    ReceivedAt = DateTime.UtcNow,
                    ProcessingAttempts = 1,
                    ClaimToken = ClaimToken,
                    LockedUntil = DateTime.UtcNow.AddMinutes(5),
                }
            );
    }

    private void SetupHandler(WebhookEventHandleResult result)
    {
        _handler
            .Setup(h =>
                h.HandleParsedAsync(
                    It.IsAny<RazorpayWebhookParseResult>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(result);
    }

    private void SetupCompleteSuccess()
    {
        _webhooks
            .Setup(w =>
                w.TryCompleteAsync(EventId, ClaimToken, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(WebhookLeaseUpdateResult.Success());
    }

    private void SetupPermanentSuccess()
    {
        _webhooks
            .Setup(w =>
                w.TryMarkPermanentFailureAsync(
                    EventId,
                    ClaimToken,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(WebhookLeaseUpdateResult.Success());
    }

    private void SetupRetrySuccess()
    {
        _webhooks
            .Setup(w =>
                w.TryMarkRetryableFailureAsync(
                    EventId,
                    ClaimToken,
                    It.IsAny<string>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(WebhookLeaseUpdateResult.Success());
    }

    private static string CapturedMinimized() =>
        """{"event":"payment.captured","payment_id":"pay_1","order_id":"order_1","entity_id":null}""";
}
