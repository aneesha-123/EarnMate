using System.Text;
using Asp.Versioning;
using EarnMate.Application.Models;
using EarnMate.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/webhooks")]
[AllowAnonymous]
public class RazorpayWebhooksController : ControllerBase
{
    private readonly IRazorpayWebhookIngressService _ingress;
    private readonly ILogger<RazorpayWebhooksController> _logger;

    public RazorpayWebhooksController(
        IRazorpayWebhookIngressService ingress,
        ILogger<RazorpayWebhooksController> logger
    )
    {
        _ingress = ingress;
        _logger = logger;
    }

    /// <summary>
    /// Razorpay webhook intake. Signature is verified over the exact raw body before any durable write.
    /// Phase 3B.1: receipt only — does not mutate Payment / PaymentAttempt.
    /// </summary>
    [HttpPost("razorpay")]
    public async Task<IActionResult> Receive(CancellationToken cancellationToken)
    {
        string rawBody;
        using (
            var reader = new StreamReader(
                Request.Body,
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: false,
                leaveOpen: true
            )
        )
        {
            rawBody = await reader.ReadToEndAsync(cancellationToken);
        }

        var signature = Request.Headers["X-Razorpay-Signature"].FirstOrDefault();
        var eventId = Request.Headers["x-razorpay-event-id"].FirstOrDefault();

        var result = await _ingress.ReceiveAsync(
            rawBody,
            signature,
            eventId,
            cancellationToken
        );

        return MapResult(result);
    }

    private IActionResult MapResult(WebhookReceiptResult result)
    {
        switch (result.Outcome)
        {
            case WebhookReceiptOutcome.Accepted:
            case WebhookReceiptOutcome.Duplicate:
                return Ok(
                    ApiResponse<object>.Ok(
                        new
                        {
                            status = result.Outcome.ToString(),
                            eventType = result.EventType,
                            eventId = result.InternalEventId,
                        },
                        result.Outcome == WebhookReceiptOutcome.Duplicate
                            ? "Webhook event already received"
                            : "Webhook event accepted"
                    )
                );

            case WebhookReceiptOutcome.InvalidSignature:
                return Unauthorized(
                    ApiResponse<object>.Fail(result.Error ?? "Webhook signature is invalid.")
                );

            case WebhookReceiptOutcome.BadRequest:
                return BadRequest(
                    ApiResponse<object>.Fail(result.Error ?? "Webhook request is invalid.")
                );

            case WebhookReceiptOutcome.ConfigurationError:
                _logger.LogWarning(
                    "Webhook configuration error — returning 503 so delivery can be retried after config fix"
                );
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    ApiResponse<object>.Fail(result.Error ?? "Webhook configuration is incomplete.")
                );

            case WebhookReceiptOutcome.PersistenceFailed:
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    ApiResponse<object>.Fail(result.Error ?? "Webhook could not be stored.")
                );

            default:
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    ApiResponse<object>.Fail("Webhook handling failed.")
                );
        }
    }
}
