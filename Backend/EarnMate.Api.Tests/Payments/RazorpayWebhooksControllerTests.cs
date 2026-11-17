using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using EarnMate.Api.Controllers;
using EarnMate.Application.Models;
using EarnMate.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Razorpay.Api;

namespace EarnMate.Api.Tests.Payments;

public class RazorpayWebhooksControllerTests
{
    private readonly Mock<IRazorpayWebhookIngressService> _ingress = new();

    [Fact]
    public void Controller_IsAllowAnonymous()
    {
        var attribute = typeof(RazorpayWebhooksController).GetCustomAttribute<AllowAnonymousAttribute>();
        Assert.NotNull(attribute);
    }

    [Fact]
    public async Task Receive_ValidIngress_Returns200()
    {
        var controller = CreateController();
        var body = """{"event":"payment.captured"}""";
        SetBody(controller, body);
        controller.Request.Headers["X-Razorpay-Signature"] = "sig";
        controller.Request.Headers["x-razorpay-event-id"] = "evt_1";
        _ingress
            .Setup(s =>
                s.ReceiveAsync(body, "sig", "evt_1", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(WebhookReceiptResult.Accepted(10, "payment.captured"));

        var result = await controller.Receive(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
    }

    [Fact]
    public async Task Receive_InvalidSignature_Returns401()
    {
        var controller = CreateController();
        SetBody(controller, "{}");
        controller.Request.Headers["X-Razorpay-Signature"] = "bad";
        controller.Request.Headers["x-razorpay-event-id"] = "evt_1";
        _ingress
            .Setup(s =>
                s.ReceiveAsync("{}", "bad", "evt_1", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(WebhookReceiptResult.InvalidSignature());

        var result = await controller.Receive(CancellationToken.None);

        var unauthorized = Assert.IsType<UnauthorizedObjectResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, unauthorized.StatusCode);
    }

    [Fact]
    public async Task Receive_PersistenceFailed_Returns503()
    {
        var controller = CreateController();
        SetBody(controller, "{}");
        controller.Request.Headers["X-Razorpay-Signature"] = "sig";
        controller.Request.Headers["x-razorpay-event-id"] = "evt_1";
        _ingress
            .Setup(s =>
                s.ReceiveAsync("{}", "sig", "evt_1", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(WebhookReceiptResult.PersistenceFailed("store failed"));

        var result = await controller.Receive(CancellationToken.None);

        var status = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, status.StatusCode);
    }

    [Fact]
    public void Sdk_VerifyWebhookSignature_AcceptsMatchingHmac_OverExactRawBody()
    {
        const string secret = "whsec_test_only";
        const string rawBody = """{"event":"order.paid","account_id":"acc_x"}""";
        var signature = ComputeHmacHex(rawBody, secret);

        Utils.verifyWebhookSignature(rawBody, signature, secret);

        // Reserialized / reformatted body must not verify against the original signature.
        var reformatted = """{"account_id":"acc_x","event":"order.paid"}""";
        Assert.ThrowsAny<Exception>(
            () => Utils.verifyWebhookSignature(reformatted, signature, secret)
        );
    }

    [Fact]
    public void Sdk_VerifyWebhookSignature_RejectsInvalidSignature()
    {
        Assert.ThrowsAny<Exception>(
            () =>
                Utils.verifyWebhookSignature(
                    """{"event":"payment.failed"}""",
                    "deadbeef",
                    "whsec_test_only"
                )
        );
    }

    private RazorpayWebhooksController CreateController()
    {
        var controller = new RazorpayWebhooksController(
            _ingress.Object,
            Mock.Of<Microsoft.Extensions.Logging.ILogger<RazorpayWebhooksController>>()
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        return controller;
    }

    private static void SetBody(ControllerBase controller, string body)
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        controller.Request.Body = new MemoryStream(bytes);
        controller.Request.ContentLength = bytes.Length;
        controller.Request.ContentType = "application/json";
    }

    private static string ComputeHmacHex(string payload, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.ASCII.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.ASCII.GetBytes(payload));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
