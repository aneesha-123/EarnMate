using EarnMate.Application.Payments;

namespace EarnMate.Application.Tests.Payments;

/// <summary>
/// Unit tests for minimized-payload parsing. Payloads mirror ingress serialization:
/// {"event","payment_id","order_id","entity_id"}.
/// </summary>
public class RazorpayWebhookPayloadParserTests
{
    private readonly RazorpayWebhookPayloadParser _sut = new();

    [Fact]
    public void A_ValidPaymentCaptured()
    {
        // Ingress: payment entity supplies payment_id + order_id; entity_id stays null without order wrapper.
        var result = _sut.ParseMinimizedPayload(
            """{"event":"payment.captured","payment_id":"pay_1","order_id":"order_1","entity_id":null}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.ValidSupportedEvent, result.Status);
        Assert.NotNull(result.Payload);
        Assert.Equal("payment.captured", result.Payload!.EventType);
        Assert.Equal("pay_1", result.Payload.ProviderPaymentId);
        Assert.Equal("order_1", result.Payload.ProviderOrderId);
        Assert.Null(result.Payload.ProviderEntityId);
        Assert.True(result.Payload.IsRecognizedLifecycleEvent);
    }

    [Fact]
    public void B_ValidPaymentAuthorized()
    {
        var result = _sut.ParseMinimizedPayload(
            """{"event":"payment.authorized","payment_id":"pay_2","order_id":"order_2","entity_id":null}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.ValidSupportedEvent, result.Status);
        Assert.Equal("payment.authorized", result.Payload!.EventType);
        Assert.Equal("pay_2", result.Payload.ProviderPaymentId);
        Assert.Equal("order_2", result.Payload.ProviderOrderId);
    }

    [Fact]
    public void C_ValidPaymentFailed()
    {
        var result = _sut.ParseMinimizedPayload(
            """{"event":"payment.failed","payment_id":"pay_3","order_id":"order_3","entity_id":null}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.ValidSupportedEvent, result.Status);
        Assert.Equal("payment.failed", result.Payload!.EventType);
        Assert.Equal("pay_3", result.Payload.ProviderPaymentId);
    }

    [Fact]
    public void D_ValidOrderPaid()
    {
        // Ingress: order wrapper sets order_id and entity_id from order.entity.id; payment_id may be null.
        var result = _sut.ParseMinimizedPayload(
            """{"event":"order.paid","payment_id":null,"order_id":"order_9","entity_id":"order_9"}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.ValidSupportedEvent, result.Status);
        Assert.Equal("order.paid", result.Payload!.EventType);
        Assert.Null(result.Payload.ProviderPaymentId);
        Assert.Equal("order_9", result.Payload.ProviderOrderId);
        Assert.Equal("order_9", result.Payload.ProviderEntityId);
        Assert.True(result.Payload.IsRecognizedLifecycleEvent);
    }

    [Fact]
    public void E_UnknownEvent_ValidUnsupported()
    {
        var result = _sut.ParseMinimizedPayload(
            """{"event":"invoice.paid","payment_id":"pay_x","order_id":null,"entity_id":null,"refund_id":null,"transfer_id":null}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.ValidUnsupportedEvent, result.Status);
        Assert.Equal("invoice.paid", result.Payload!.EventType);
        Assert.Equal("pay_x", result.Payload.ProviderPaymentId);
        Assert.False(result.Payload.IsRecognizedLifecycleEvent);
    }

    [Fact]
    public void E2_RefundProcessed_WithRefundId_Valid()
    {
        var result = _sut.ParseMinimizedPayload(
            """{"event":"refund.processed","payment_id":"pay_x","order_id":null,"entity_id":null,"refund_id":"rfnd_1"}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.ValidSupportedEvent, result.Status);
        Assert.Equal("refund.processed", result.Payload!.EventType);
        Assert.Equal("rfnd_1", result.Payload.ProviderRefundId);
        Assert.Equal("pay_x", result.Payload.ProviderPaymentId);
        Assert.True(result.Payload.IsRecognizedLifecycleEvent);
    }

    [Fact]
    public void E3_RefundProcessed_MissingRefundId_Incomplete()
    {
        var result = _sut.ParseMinimizedPayload(
            """{"event":"refund.processed","payment_id":"pay_x","order_id":null,"entity_id":null,"refund_id":null}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.RecognizedIncompleteIdentifiers, result.Status);
        Assert.Contains("refund_id", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void F_MissingEventName_Malformed()
    {
        var result = _sut.ParseMinimizedPayload(
            """{"payment_id":"pay_1","order_id":"order_1","entity_id":null}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.Malformed, result.Status);
        Assert.Contains("event", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void G_EmptyPayload_Malformed()
    {
        Assert.Equal(
            RazorpayWebhookParseStatus.Malformed,
            _sut.ParseMinimizedPayload("").Status
        );
        Assert.Equal(
            RazorpayWebhookParseStatus.Malformed,
            _sut.ParseMinimizedPayload(null).Status
        );
        Assert.Equal(
            RazorpayWebhookParseStatus.Malformed,
            _sut.ParseMinimizedPayload("   ").Status
        );
    }

    [Fact]
    public void H_InvalidJson_Malformed()
    {
        var result = _sut.ParseMinimizedPayload("{not-json");

        Assert.Equal(RazorpayWebhookParseStatus.Malformed, result.Status);
        Assert.Contains("JSON", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void I_MissingPaymentId_OnPaymentEvent_Incomplete()
    {
        var result = _sut.ParseMinimizedPayload(
            """{"event":"payment.captured","payment_id":null,"order_id":"order_1","entity_id":null}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.RecognizedIncompleteIdentifiers, result.Status);
        Assert.Contains("payment_id", result.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("order_1", result.Payload!.ProviderOrderId);
    }

    [Fact]
    public void J_MissingOrderId_OnPaymentEvent_Incomplete()
    {
        var result = _sut.ParseMinimizedPayload(
            """{"event":"payment.captured","payment_id":"pay_1","order_id":null,"entity_id":null}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.RecognizedIncompleteIdentifiers, result.Status);
        Assert.Contains("order_id", result.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("pay_1", result.Payload!.ProviderPaymentId);
    }

    [Fact]
    public void K_MissingEntityId_OnPaymentEvent_StillValid()
    {
        // Verified ingress behavior: payment-only envelopes leave entity_id null.
        var result = _sut.ParseMinimizedPayload(
            """{"event":"payment.captured","payment_id":"pay_1","order_id":"order_1","entity_id":null}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.ValidSupportedEvent, result.Status);
        Assert.Null(result.Payload!.ProviderEntityId);
    }

    [Fact]
    public void K2_MissingOrderId_OnOrderPaid_Incomplete()
    {
        var result = _sut.ParseMinimizedPayload(
            """{"event":"order.paid","payment_id":null,"order_id":null,"entity_id":"order_9"}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.RecognizedIncompleteIdentifiers, result.Status);
        Assert.Contains("order_id", result.Error!, StringComparison.OrdinalIgnoreCase);
        // entity_id must not be promoted to ProviderOrderId
        Assert.Null(result.Payload!.ProviderOrderId);
        Assert.Equal("order_9", result.Payload.ProviderEntityId);
    }

    [Fact]
    public void L_NullIdentifiers_Normalized()
    {
        var result = _sut.ParseMinimizedPayload(
            """{"event":"payment.authorized","payment_id":null,"order_id":null,"entity_id":null}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.RecognizedIncompleteIdentifiers, result.Status);
        Assert.Null(result.Payload!.ProviderPaymentId);
        Assert.Null(result.Payload.ProviderOrderId);
        Assert.Null(result.Payload.ProviderEntityId);
    }

    [Fact]
    public void M_WrongJsonTypes_Malformed()
    {
        var result = _sut.ParseMinimizedPayload(
            """{"event":"payment.captured","payment_id":123,"order_id":"order_1","entity_id":null}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.Malformed, result.Status);
        Assert.Contains("payment_id", result.Error!, StringComparison.OrdinalIgnoreCase);

        var eventNotString = _sut.ParseMinimizedPayload(
            """{"event":true,"payment_id":"pay_1","order_id":"order_1","entity_id":null}"""
        );
        Assert.Equal(RazorpayWebhookParseStatus.Malformed, eventNotString.Status);
    }

    [Fact]
    public void N_ExtraUnknownProperties_Ignored()
    {
        var result = _sut.ParseMinimizedPayload(
            """{"event":"payment.captured","payment_id":"pay_1","order_id":"order_1","entity_id":null,"amount":15000,"currency":"INR"}"""
        );

        Assert.Equal(RazorpayWebhookParseStatus.ValidSupportedEvent, result.Status);
        Assert.Equal("pay_1", result.Payload!.ProviderPaymentId);
        Assert.Equal("order_1", result.Payload.ProviderOrderId);
    }

    [Fact]
    public void O_EntityId_IsNotConfusedWithPaymentId()
    {
        // order.paid: entity_id is the order id, not a payment id.
        var orderPaid = _sut.ParseMinimizedPayload(
            """{"event":"order.paid","payment_id":null,"order_id":"order_abc","entity_id":"order_abc"}"""
        );
        Assert.Equal(RazorpayWebhookParseStatus.ValidSupportedEvent, orderPaid.Status);
        Assert.Null(orderPaid.Payload!.ProviderPaymentId);
        Assert.Equal("order_abc", orderPaid.Payload.ProviderOrderId);
        Assert.Equal("order_abc", orderPaid.Payload.ProviderEntityId);

        // payment.captured with only entity_id present must not invent a payment id from entity_id.
        var paymentMissingPayId = _sut.ParseMinimizedPayload(
            """{"event":"payment.captured","payment_id":null,"order_id":"order_1","entity_id":"pay_should_not_become_payment"}"""
        );
        Assert.Equal(
            RazorpayWebhookParseStatus.RecognizedIncompleteIdentifiers,
            paymentMissingPayId.Status
        );
        Assert.Null(paymentMissingPayId.Payload!.ProviderPaymentId);
        Assert.Equal(
            "pay_should_not_become_payment",
            paymentMissingPayId.Payload.ProviderEntityId
        );
    }
}
