using EarnMate.Application.Contracts;
using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EarnMate.Application.Tests.Payments;

public class RazorpayWebhookIngressServiceTests
{
    private const string EventId = "evt_test_1";
    private const string RawBody =
        """{"event":"payment.captured","payload":{"payment":{"entity":{"id":"pay_1","order_id":"order_1"}}}}""";

    private readonly Mock<IPaymentProvider> _provider = new();
    private readonly Mock<IPaymentWebhookEventRepository> _webhooks = new();
    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly RazorpayWebhookIngressService _sut;

    public RazorpayWebhookIngressServiceTests()
    {
        _sut = new RazorpayWebhookIngressService(
            _provider.Object,
            _webhooks.Object,
            _payments.Object,
            NullLogger<RazorpayWebhookIngressService>.Instance
        );
    }

    [Fact]
    public async Task Receive_ValidSignature_PersistsReceived()
    {
        _webhooks
            .Setup(w =>
                w.GetByProviderEventIdAsync("Razorpay", EventId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((PaymentWebhookEvent?)null);
        _provider.Setup(p => p.VerifyWebhookSignature(RawBody, "sig_ok")).Returns(true);
        PaymentWebhookEvent? saved = null;
        _webhooks
            .Setup(w => w.AddAsync(It.IsAny<PaymentWebhookEvent>(), It.IsAny<CancellationToken>()))
            .Callback<PaymentWebhookEvent, CancellationToken>(
                (row, _) =>
                {
                    row.Id = 42;
                    saved = row;
                }
            )
            .Returns(Task.CompletedTask);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());

        var result = await _sut.ReceiveAsync(RawBody, "sig_ok", EventId);

        Assert.Equal(WebhookReceiptOutcome.Accepted, result.Outcome);
        Assert.Equal(42, result.InternalEventId);
        Assert.Equal("payment.captured", result.EventType);
        Assert.NotNull(saved);
        Assert.True(saved!.SignatureVerified);
        Assert.Equal(PaymentWebhookProcessingStatus.Received, saved.ProcessingStatus);
        Assert.Equal(0, saved.ProcessingAttempts);
        Assert.Null(saved.ProcessedAt);
        Assert.Contains("payment.captured", saved.PayloadMinimized);
        Assert.Contains("pay_1", saved.PayloadMinimized);
        Assert.DoesNotContain("card", saved.PayloadMinimized, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Receive_InvalidSignature_DoesNotInsert()
    {
        _webhooks
            .Setup(w =>
                w.GetByProviderEventIdAsync("Razorpay", EventId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((PaymentWebhookEvent?)null);
        _provider.Setup(p => p.VerifyWebhookSignature(RawBody, "bad")).Returns(false);

        var result = await _sut.ReceiveAsync(RawBody, "bad", EventId);

        Assert.Equal(WebhookReceiptOutcome.InvalidSignature, result.Outcome);
        _webhooks.Verify(
            w => w.AddAsync(It.IsAny<PaymentWebhookEvent>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        _payments.Verify(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Receive_MissingSignature_BadRequest()
    {
        var result = await _sut.ReceiveAsync(RawBody, null, EventId);

        Assert.Equal(WebhookReceiptOutcome.BadRequest, result.Outcome);
        _provider.Verify(
            p => p.VerifyWebhookSignature(It.IsAny<string>(), It.IsAny<string>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Receive_MissingEventId_BadRequest()
    {
        var result = await _sut.ReceiveAsync(RawBody, "sig_ok", " ");

        Assert.Equal(WebhookReceiptOutcome.BadRequest, result.Outcome);
        _provider.Verify(
            p => p.VerifyWebhookSignature(It.IsAny<string>(), It.IsAny<string>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Receive_MissingWebhookSecret_ConfigurationError()
    {
        _webhooks
            .Setup(w =>
                w.GetByProviderEventIdAsync("Razorpay", EventId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((PaymentWebhookEvent?)null);
        _provider
            .Setup(p => p.VerifyWebhookSignature(RawBody, "sig_ok"))
            .Throws(
                new InvalidOperationException(
                    "Razorpay WebhookSecret is not configured. Set Razorpay__WebhookSecret."
                )
            );

        var result = await _sut.ReceiveAsync(RawBody, "sig_ok", EventId);

        Assert.Equal(WebhookReceiptOutcome.ConfigurationError, result.Outcome);
        _webhooks.Verify(
            w => w.AddAsync(It.IsAny<PaymentWebhookEvent>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Receive_DuplicateEventId_ReturnsDuplicateWithoutInsert()
    {
        _provider.Setup(p => p.VerifyWebhookSignature(RawBody, "sig_ok")).Returns(true);
        _webhooks
            .Setup(w =>
                w.GetByProviderEventIdAsync("Razorpay", EventId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new PaymentWebhookEvent
                {
                    Id = 7,
                    Provider = "Razorpay",
                    ProviderEventId = EventId,
                    EventType = "payment.captured",
                    ProcessingStatus = PaymentWebhookProcessingStatus.Received,
                    SignatureVerified = true,
                    ReceivedAt = DateTime.UtcNow,
                }
            );

        var result = await _sut.ReceiveAsync(RawBody, "sig_ok", EventId);

        Assert.Equal(WebhookReceiptOutcome.Duplicate, result.Outcome);
        Assert.Equal(7, result.InternalEventId);
        _provider.Verify(p => p.VerifyWebhookSignature(RawBody, "sig_ok"), Times.Once);
        _webhooks.Verify(
            w => w.AddAsync(It.IsAny<PaymentWebhookEvent>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Receive_UniqueConstraintOnInsert_TreatedAsDuplicate()
    {
        _webhooks
            .SetupSequence(w =>
                w.GetByProviderEventIdAsync("Razorpay", EventId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((PaymentWebhookEvent?)null)
            .ReturnsAsync(
                new PaymentWebhookEvent
                {
                    Id = 9,
                    Provider = "Razorpay",
                    ProviderEventId = EventId,
                    EventType = "payment.captured",
                    ProcessingStatus = PaymentWebhookProcessingStatus.Received,
                    SignatureVerified = true,
                    ReceivedAt = DateTime.UtcNow,
                }
            );
        _provider.Setup(p => p.VerifyWebhookSignature(RawBody, "sig_ok")).Returns(true);
        _webhooks
            .Setup(w => w.AddAsync(It.IsAny<PaymentWebhookEvent>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                PaymentSaveResult.UniqueConstraintViolation(new InvalidOperationException("dup"))
            );

        var result = await _sut.ReceiveAsync(RawBody, "sig_ok", EventId);

        Assert.Equal(WebhookReceiptOutcome.Duplicate, result.Outcome);
        Assert.Equal(9, result.InternalEventId);
    }

    [Fact]
    public async Task Receive_DatabaseFailure_DoesNotReportSuccess()
    {
        _webhooks
            .Setup(w =>
                w.GetByProviderEventIdAsync("Razorpay", EventId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((PaymentWebhookEvent?)null);
        _provider.Setup(p => p.VerifyWebhookSignature(RawBody, "sig_ok")).Returns(true);
        _webhooks
            .Setup(w => w.AddAsync(It.IsAny<PaymentWebhookEvent>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Failed(new InvalidOperationException("db down")));

        var result = await _sut.ReceiveAsync(RawBody, "sig_ok", EventId);

        Assert.Equal(WebhookReceiptOutcome.PersistenceFailed, result.Outcome);
    }

    [Fact]
    public async Task Receive_UsesExactRawBody_ForSignatureVerification()
    {
        var spacedBody =
            "{ \"event\" : \"payment.authorized\", \"payload\" : { \"payment\" : { \"entity\" : { \"id\" : \"pay_2\" } } } }";
        _webhooks
            .Setup(w =>
                w.GetByProviderEventIdAsync("Razorpay", EventId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((PaymentWebhookEvent?)null);
        string? verifiedBody = null;
        _provider
            .Setup(p => p.VerifyWebhookSignature(It.IsAny<string>(), "sig_ok"))
            .Callback<string, string>((body, _) => verifiedBody = body)
            .Returns(true);
        _webhooks
            .Setup(w => w.AddAsync(It.IsAny<PaymentWebhookEvent>(), It.IsAny<CancellationToken>()))
            .Callback<PaymentWebhookEvent, CancellationToken>((row, _) => row.Id = 1)
            .Returns(Task.CompletedTask);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());

        var result = await _sut.ReceiveAsync(spacedBody, "sig_ok", EventId);

        Assert.Equal(WebhookReceiptOutcome.Accepted, result.Outcome);
        Assert.Equal(spacedBody, verifiedBody);
        Assert.Equal("payment.authorized", result.EventType);
    }

    [Fact]
    public async Task Receive_UnknownEventType_PersistedAsReceived()
    {
        var body = """{"event":"invoice.paid","payload":{}}""";
        _webhooks
            .Setup(w =>
                w.GetByProviderEventIdAsync("Razorpay", EventId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((PaymentWebhookEvent?)null);
        _provider.Setup(p => p.VerifyWebhookSignature(body, "sig_ok")).Returns(true);
        PaymentWebhookEvent? saved = null;
        _webhooks
            .Setup(w => w.AddAsync(It.IsAny<PaymentWebhookEvent>(), It.IsAny<CancellationToken>()))
            .Callback<PaymentWebhookEvent, CancellationToken>(
                (row, _) =>
                {
                    row.Id = 3;
                    saved = row;
                }
            )
            .Returns(Task.CompletedTask);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());

        var result = await _sut.ReceiveAsync(body, "sig_ok", EventId);

        Assert.Equal(WebhookReceiptOutcome.Accepted, result.Outcome);
        Assert.Equal("invoice.paid", result.EventType);
        Assert.Equal(PaymentWebhookProcessingStatus.Received, saved!.ProcessingStatus);
        Assert.DoesNotContain(
            "invoice.paid",
            RazorpayWebhookIngressService.KnownPaymentLifecycleEvents
        );
    }

    [Fact]
    public async Task Receive_InvalidJson_BadRequestWithoutInsert()
    {
        _webhooks
            .Setup(w =>
                w.GetByProviderEventIdAsync("Razorpay", EventId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((PaymentWebhookEvent?)null);
        _provider.Setup(p => p.VerifyWebhookSignature("not-json", "sig_ok")).Returns(true);

        var result = await _sut.ReceiveAsync("not-json", "sig_ok", EventId);

        Assert.Equal(WebhookReceiptOutcome.BadRequest, result.Outcome);
        _webhooks.Verify(
            w => w.AddAsync(It.IsAny<PaymentWebhookEvent>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }
}
