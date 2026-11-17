using System.Net.Sockets;
using EarnMate.Application.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Razorpay.Api;

namespace EarnMate.Infrastructure.Payments;

public class RazorpayPaymentProvider : IPaymentProvider
{
    private readonly RazorpayOptions _options;
    private readonly ILogger<RazorpayPaymentProvider> _logger;

    public RazorpayPaymentProvider(
        IOptions<RazorpayOptions> options,
        ILogger<RazorpayPaymentProvider> logger
    )
    {
        _options = options.Value;
        _logger = logger;
    }

    public string ProviderName => "Razorpay";

    public string PublicKeyId
    {
        get
        {
            EnsureConfigured();
            return _options.KeyId;
        }
    }

    public Task<ProviderOrderCreateResult> CreateOrderAsync(
        ProviderOrderCreateRequest request,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureConfigured();

        try
        {
            var client = CreateClient();
            var input = new Dictionary<string, object>
            {
                ["amount"] = request.AmountSubunits,
                ["currency"] = request.Currency,
                ["receipt"] = request.Receipt,
                ["notes"] = request.Notes.ToDictionary(
                    pair => pair.Key,
                    pair => (object)pair.Value
                ),
            };

            Order order = client.Order.Create(input);
            var orderId = order["id"]?.ToString();
            if (string.IsNullOrWhiteSpace(orderId))
            {
                return Task.FromResult(
                    new ProviderOrderCreateResult
                    {
                        Succeeded = false,
                        ErrorCode = "missing_order_id",
                        ErrorMessage = "Razorpay did not return an order id.",
                    }
                );
            }

            long? amount = null;
            if (order["amount"] != null)
            {
                if (long.TryParse(order["amount"].ToString(), out long parsedAmount))
                {
                    amount = parsedAmount;
                }
            }

            return Task.FromResult(
                new ProviderOrderCreateResult
                {
                    Succeeded = true,
                    ProviderOrderId = orderId,
                    AmountSubunits = amount ?? request.AmountSubunits,
                    Currency = order["currency"]?.ToString() ?? request.Currency,
                }
            );
        }
        catch (Exception ex) when (IsAmbiguousTransportFailure(ex))
        {
            _logger.LogError(
                ex,
                "Ambiguous failure creating Razorpay order for receipt {Receipt}",
                request.Receipt
            );
            return Task.FromResult(
                new ProviderOrderCreateResult
                {
                    Succeeded = false,
                    IsAmbiguousFailure = true,
                    ErrorCode = "provider_timeout",
                    ErrorMessage =
                        "Razorpay order creation timed out or failed ambiguously. Do not retry until reconciled.",
                }
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Razorpay order creation failed for receipt {Receipt}", request.Receipt);
            return Task.FromResult(
                new ProviderOrderCreateResult
                {
                    Succeeded = false,
                    ErrorCode = "provider_error",
                    ErrorMessage = "Razorpay order could not be created.",
                }
            );
        }
    }

    public Task<ProviderPaymentDetails?> FetchPaymentAsync(
        string providerPaymentId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureConfigured();

        try
        {
            var client = CreateClient();
            Payment payment = client.Payment.Fetch(providerPaymentId);

            var orderId = payment["order_id"]?.ToString() ?? string.Empty;
            var status = payment["status"]?.ToString() ?? string.Empty;
            var currency = payment["currency"]?.ToString() ?? string.Empty;
            long amount = 0;
            if (payment["amount"] != null)
            {
                long.TryParse(payment["amount"].ToString(), out amount);
            }

            var captured = false;
            if (payment["captured"] != null)
            {
                bool.TryParse(payment["captured"].ToString(), out captured);
            }

            if (
                string.Equals(status, "captured", StringComparison.OrdinalIgnoreCase)
                || string.Equals(status, "authorized", StringComparison.OrdinalIgnoreCase)
                    && captured
            )
            {
                captured = captured || string.Equals(status, "captured", StringComparison.OrdinalIgnoreCase);
            }

            return Task.FromResult<ProviderPaymentDetails?>(
                new ProviderPaymentDetails
                {
                    ProviderPaymentId = providerPaymentId,
                    ProviderOrderId = orderId,
                    AmountSubunits = amount,
                    Currency = currency,
                    Status = status,
                    Captured =
                        captured
                        || string.Equals(status, "captured", StringComparison.OrdinalIgnoreCase),
                }
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch Razorpay payment {PaymentId}", providerPaymentId);
            return Task.FromResult<ProviderPaymentDetails?>(null);
        }
    }

    public bool VerifyCheckoutSignature(
        string providerOrderId,
        string providerPaymentId,
        string signature,
        int? paymentAttemptId = null
    )
    {
        EnsureConfigured();

        try
        {
            // Official SDK: Utils.verifyPaymentSignature — HMAC SHA256 of order_id|payment_id.
            // Do not log signature, Key Secret, or SDK exception text (may echo submitted values).
            _ = new RazorpayClient(_options.KeyId, _options.KeySecret);
            var options = new Dictionary<string, string>
            {
                ["razorpay_order_id"] = providerOrderId,
                ["razorpay_payment_id"] = providerPaymentId,
                ["razorpay_signature"] = signature,
            };
            Utils.verifyPaymentSignature(options);
            return true;
        }
        catch (Exception)
        {
            if (paymentAttemptId is int attemptId)
            {
                _logger.LogWarning(
                    "Razorpay checkout signature verification failed for PaymentAttemptId {PaymentAttemptId}",
                    attemptId
                );
            }
            else
            {
                _logger.LogWarning("Razorpay checkout signature verification failed");
            }

            return false;
        }
    }

    public bool VerifyWebhookSignature(string rawBody, string signature)
    {
        if (string.IsNullOrWhiteSpace(_options.WebhookSecret))
        {
            throw new InvalidOperationException(
                "Razorpay WebhookSecret is not configured. Set Razorpay__WebhookSecret."
            );
        }

        if (string.IsNullOrEmpty(rawBody) || string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        try
        {
            // Official SDK: Utils.verifyWebhookSignature(rawBody, signature, webhookSecret).
            // Must use the exact raw body — never a re-serialized JSON document.
            Utils.verifyWebhookSignature(rawBody, signature, _options.WebhookSecret);
            return true;
        }
        catch (Exception)
        {
            _logger.LogWarning("Razorpay webhook signature verification failed");
            return false;
        }
    }

    public Task<ProviderTransferCreateResult> CreateTransferAsync(
        ProviderTransferCreateRequest request,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Razorpay Route / linked-account transfers are not approved for this deployment.
        // Do not invent SDK calls or execute live transfers.
        _logger.LogWarning(
            "CreateTransferAsync blocked: Razorpay Route transfers are not configured for EarnMate (payment {PaymentId}).",
            request.ProviderPaymentId
        );
        return Task.FromResult(
            new ProviderTransferCreateResult
            {
                Succeeded = false,
                ErrorCode = "transfers_not_configured",
                ErrorMessage =
                    "Razorpay Route transfers are not configured for this EarnMate deployment. No provider HTTP call was made.",
            }
        );
    }

    public Task<ProviderTransferDetails?> FetchTransferAsync(
        string providerTransferId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        _logger.LogWarning(
            "FetchTransferAsync blocked: Razorpay Route transfers are not configured (transfer {TransferId}).",
            providerTransferId
        );
        return Task.FromResult<ProviderTransferDetails?>(null);
    }

    private RazorpayClient CreateClient() => new(_options.KeyId, _options.KeySecret);

    private void EnsureConfigured()
    {
        if (!_options.Enabled)
        {
            throw new InvalidOperationException("Razorpay provider is disabled.");
        }

        if (string.IsNullOrWhiteSpace(_options.KeyId) || string.IsNullOrWhiteSpace(_options.KeySecret))
        {
            throw new InvalidOperationException(
                "Razorpay KeyId/KeySecret are not configured. Set Razorpay__KeyId and Razorpay__KeySecret."
            );
        }
    }

    private static bool IsAmbiguousTransportFailure(Exception ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (
                current is TimeoutException
                || current is TaskCanceledException
                || current is SocketException
                || current is HttpRequestException
            )
            {
                return true;
            }

            var name = current.GetType().Name;
            if (
                name.Contains("Timeout", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Socket", StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        return false;
    }
}
