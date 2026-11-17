using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using EarnMate.Application.Contracts;
using EarnMate.Application.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EarnMate.Infrastructure.Payments;

/// <summary>
/// Typed HttpClient for verified Razorpay Route Linked Account APIs:
/// POST /v2/accounts (composite) and GET /v2/accounts/:account_id.
/// Does not invent SDK methods; uses official REST contracts.
/// </summary>
public sealed class RazorpayRouteAccountClient : IRazorpayRouteAccountClient
{
    private static readonly JsonSerializerOptions JsonOptions =
        new()
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

    private readonly HttpClient _http;
    private readonly RazorpayOptions _razorpay;
    private readonly RazorpayRouteOptions _route;
    private readonly ILogger<RazorpayRouteAccountClient> _logger;

    public RazorpayRouteAccountClient(
        HttpClient http,
        IOptions<RazorpayOptions> razorpay,
        IOptions<RazorpayRouteOptions> route,
        ILogger<RazorpayRouteAccountClient> logger
    )
    {
        _http = http;
        _razorpay = razorpay.Value;
        _route = route.Value;
        _logger = logger;
    }

    public bool IsConfigured =>
        _route.Enabled
        && _razorpay.Enabled
        && !string.IsNullOrWhiteSpace(_razorpay.KeyId)
        && !string.IsNullOrWhiteSpace(_razorpay.KeySecret);

    public async Task<ProviderLinkedAccountCreateResult> CreateCompositeLinkedAccountAsync(
        ProviderLinkedAccountCreateRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (!IsConfigured)
        {
            return new ProviderLinkedAccountCreateResult
            {
                Succeeded = false,
                ErrorCode = "route_not_configured",
                ErrorMessage =
                    "Razorpay Route onboarding is not configured. Enable RazorpayRoute and Razorpay with approved credentials.",
            };
        }

        var body = BuildCompositeBody(request);
        using var message = new HttpRequestMessage(HttpMethod.Post, "v2/accounts")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(body, JsonOptions),
                Encoding.UTF8,
                "application/json"
            ),
        };
        message.Headers.TryAddWithoutValidation("Idempotency-Key", request.IdempotencyKey);
        ApplyBasicAuth(message);

        try
        {
            using var response = await _http.SendAsync(message, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return MapHttpFailure(response.StatusCode, raw, request.ReferenceId);
            }

            var parsed = ParseAccount(raw);
            if (parsed is null || string.IsNullOrWhiteSpace(parsed.ProviderAccountId))
            {
                return new ProviderLinkedAccountCreateResult
                {
                    Succeeded = false,
                    ErrorCode = "invalid_provider_response",
                    ErrorMessage = "Razorpay did not return a linked account id.",
                };
            }

            _logger.LogInformation(
                "Razorpay Route linked account created for reference {ReferenceId} as {AccountId} with activation {Activation}.",
                request.ReferenceId,
                parsed.ProviderAccountId,
                parsed.ProductActivationStatus
            );

            return new ProviderLinkedAccountCreateResult { Succeeded = true, Account = parsed };
        }
        catch (Exception ex) when (IsAmbiguous(ex))
        {
            _logger.LogError(
                ex,
                "Ambiguous failure creating Razorpay Route linked account for reference {ReferenceId}.",
                request.ReferenceId
            );
            return new ProviderLinkedAccountCreateResult
            {
                Succeeded = false,
                IsAmbiguousFailure = true,
                ErrorCode = "provider_timeout",
                ErrorMessage =
                    "Razorpay Route account creation timed out or failed ambiguously. Do not invent an account id; sync or retry carefully.",
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Razorpay Route linked account create failed for reference {ReferenceId}.",
                request.ReferenceId
            );
            return new ProviderLinkedAccountCreateResult
            {
                Succeeded = false,
                ErrorCode = "provider_error",
                ErrorMessage = "Razorpay Route account could not be created.",
            };
        }
    }

    public async Task<ProviderLinkedAccountDetails?> FetchLinkedAccountAsync(
        string providerAccountId,
        CancellationToken cancellationToken = default
    )
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(providerAccountId))
        {
            return null;
        }

        using var message = new HttpRequestMessage(
            HttpMethod.Get,
            $"v2/accounts/{Uri.EscapeDataString(providerAccountId.Trim())}"
        );
        ApplyBasicAuth(message);

        try
        {
            using var response = await _http.SendAsync(message, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Fetch linked account {AccountId} failed with HTTP {Status}.",
                    providerAccountId,
                    (int)response.StatusCode
                );
                return null;
            }

            return ParseAccount(raw);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch Razorpay linked account {AccountId}.", providerAccountId);
            return null;
        }
    }

    private void ApplyBasicAuth(HttpRequestMessage message)
    {
        var token = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{_razorpay.KeyId}:{_razorpay.KeySecret}")
        );
        message.Headers.Authorization = new AuthenticationHeaderValue("Basic", token);
    }

    private static Dictionary<string, object?> BuildCompositeBody(
        ProviderLinkedAccountCreateRequest request
    )
    {
        object settlement;
        if (string.Equals(request.SettlementMethod, "upi", StringComparison.OrdinalIgnoreCase))
        {
            settlement = new Dictionary<string, object?>
            {
                ["method"] = "upi",
                ["upi"] = new Dictionary<string, object?>
                {
                    ["vpa"] = request.UpiVpa,
                    ["beneficiary_name"] = request.UpiBeneficiaryName,
                    ["currency"] = "INR",
                    ["is_default"] = true,
                },
            };
        }
        else
        {
            settlement = new Dictionary<string, object?>
            {
                ["method"] = "bank_account",
                ["bank_account"] = new Dictionary<string, object?>
                {
                    ["account_number"] = request.BankAccountNumber,
                    ["beneficiary_name"] = request.BankBeneficiaryName,
                    ["code_type"] = "ifsc",
                    ["code"] = request.BankIfsc,
                    ["currency"] = "INR",
                    ["is_default"] = true,
                },
            };
        }

        return new Dictionary<string, object?>
        {
            ["type"] = "route",
            ["tnc_accepted"] = true,
            ["reference_id"] = request.ReferenceId,
            ["legal_business_name"] = request.LegalBusinessName,
            ["business_type"] = "individual",
            ["email"] = request.Email,
            ["phone"] = request.Phone,
            ["notes"] = request.Notes.ToDictionary(pair => pair.Key, pair => (object)pair.Value),
            ["settlement_accounts"] = new[] { settlement },
        };
    }

    private ProviderLinkedAccountCreateResult MapHttpFailure(
        HttpStatusCode status,
        string raw,
        string referenceId
    )
    {
        var (code, description) = TryReadError(raw);
        _logger.LogWarning(
            "Razorpay Route create failed for reference {ReferenceId} with HTTP {Status} code {Code}.",
            referenceId,
            (int)status,
            code
        );

        return new ProviderLinkedAccountCreateResult
        {
            Succeeded = false,
            ErrorCode = code ?? $"http_{(int)status}",
            ErrorMessage = string.IsNullOrWhiteSpace(description)
                ? "Razorpay rejected the linked account request."
                : description,
        };
    }

    private static (string? Code, string? Description) TryReadError(string raw)
    {
        try
        {
            using var doc = JsonDocument.Parse(raw);
            if (
                doc.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.Object
            )
            {
                var code = error.TryGetProperty("code", out var c) ? c.GetString() : null;
                var description = error.TryGetProperty("description", out var d)
                    ? d.GetString()
                    : null;
                return (code, description);
            }
        }
        catch (JsonException)
        {
            // ignore parse — never log raw body (may contain bank details)
        }

        return (null, null);
    }

    private static ProviderLinkedAccountDetails? ParseAccount(string raw)
    {
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            var id = root.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            string? productId = null;
            string? activation = null;
            if (
                root.TryGetProperty("product_config", out var product)
                && product.ValueKind == JsonValueKind.Object
            )
            {
                productId = product.TryGetProperty("id", out var pid) ? pid.GetString() : null;
                activation = product.TryGetProperty("activation_status", out var act)
                    ? act.GetString()
                    : null;
            }

            return new ProviderLinkedAccountDetails
            {
                ProviderAccountId = id,
                ReferenceId = root.TryGetProperty("reference_id", out var refId)
                    ? refId.GetString()
                    : null,
                AccountStatus = root.TryGetProperty("status", out var st) ? st.GetString() : null,
                ProviderProductId = productId,
                ProductActivationStatus = activation,
                Email = root.TryGetProperty("email", out var email) ? email.GetString() : null,
                Phone = root.TryGetProperty("phone", out var phone) ? phone.GetString() : null,
                LegalBusinessName = root.TryGetProperty("legal_business_name", out var name)
                    ? name.GetString()
                    : null,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsAmbiguous(Exception ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (
                current is TimeoutException
                || current is TaskCanceledException
                || current is HttpRequestException
            )
            {
                return true;
            }
        }

        return false;
    }
}
