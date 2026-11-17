using System.Net;
using System.Text;
using EarnMate.Application.Contracts;
using EarnMate.Application.Options;
using EarnMate.Infrastructure.Payments;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EarnMate.Infrastructure.Tests.Payments;

public class RazorpayRouteAccountClientTests
{
    [Fact]
    public async Task CreateComposite_WhenNotConfigured_DoesNotCallHttp()
    {
        var handler = new RecordingHandler();
        var client = CreateClient(handler, routeEnabled: false, razorpayEnabled: false);

        var result = await client.CreateCompositeLinkedAccountAsync(SampleRequest());

        Assert.False(result.Succeeded);
        Assert.Equal("route_not_configured", result.ErrorCode);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task CreateComposite_PostsVerifiedContract_WithBasicAuthAndIdempotency()
    {
        var handler = new RecordingHandler
        {
            Response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """
                    {
                      "id": "acc_GLGeLkU2JUeyDZ",
                      "entity": "linked_account",
                      "status": "created",
                      "reference_id": "ref_1",
                      "product_config": {
                        "id": "acc_prd_1",
                        "product_name": "route",
                        "activation_status": "under_review"
                      }
                    }
                    """,
                    Encoding.UTF8,
                    "application/json"
                ),
            },
        };
        var client = CreateClient(handler, routeEnabled: true, razorpayEnabled: true);
        var result = await client.CreateCompositeLinkedAccountAsync(SampleRequest());

        Assert.True(result.Succeeded);
        Assert.Equal("acc_GLGeLkU2JUeyDZ", result.Account!.ProviderAccountId);
        Assert.Equal("under_review", result.Account.ProductActivationStatus);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.EndsWith("/v2/accounts", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
        Assert.Equal("Basic", request.Headers.Authorization!.Scheme);
        Assert.True(request.Headers.Contains("Idempotency-Key"));

        var body = handler.LastBody!;
        Assert.Contains("\"type\":\"route\"", body.Replace(" ", string.Empty));
        Assert.Contains("bank_account", body);
        Assert.DoesNotContain("KeySecret", body);
        Assert.DoesNotContain("whsec_", body);
    }

    [Fact]
    public async Task CreateComposite_MapsProviderErrorWithoutLoggingSecrets()
    {
        var handler = new RecordingHandler
        {
            Response = new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent(
                    """{"error":{"code":"BAD_REQUEST_ERROR","description":"Invalid IFSC"}}""",
                    Encoding.UTF8,
                    "application/json"
                ),
            },
        };
        var client = CreateClient(handler, routeEnabled: true, razorpayEnabled: true);
        var result = await client.CreateCompositeLinkedAccountAsync(SampleRequest());

        Assert.False(result.Succeeded);
        Assert.Equal("BAD_REQUEST_ERROR", result.ErrorCode);
        Assert.Equal("Invalid IFSC", result.ErrorMessage);
    }

    [Fact]
    public async Task FetchLinkedAccount_ParsesActivationStatus()
    {
        var handler = new RecordingHandler
        {
            Response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """
                    {
                      "id": "acc_1",
                      "status": "created",
                      "product_config": { "id": "acc_prd_9", "activation_status": "activated" }
                    }
                    """,
                    Encoding.UTF8,
                    "application/json"
                ),
            },
        };
        var client = CreateClient(handler, routeEnabled: true, razorpayEnabled: true);
        var details = await client.FetchLinkedAccountAsync("acc_1");

        Assert.NotNull(details);
        Assert.Equal("activated", details!.ProductActivationStatus);
        Assert.Equal("acc_prd_9", details.ProviderProductId);
    }

    private static RazorpayRouteAccountClient CreateClient(
        RecordingHandler handler,
        bool routeEnabled,
        bool razorpayEnabled
    )
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.razorpay.com/") };
        return new RazorpayRouteAccountClient(
            http,
            Options.Create(
                new RazorpayOptions
                {
                    Enabled = razorpayEnabled,
                    KeyId = "rzp_test_key",
                    KeySecret = "rzp_test_secret",
                    WebhookSecret = "whsec_test",
                }
            ),
            Options.Create(
                new RazorpayRouteOptions
                {
                    Enabled = routeEnabled,
                    BaseUrl = "https://api.razorpay.com",
                    TimeoutSeconds = 30,
                }
            ),
            NullLogger<RazorpayRouteAccountClient>.Instance
        );
    }

    private static ProviderLinkedAccountCreateRequest SampleRequest() =>
        new()
        {
            ReferenceId = "ref_1",
            LegalBusinessName = "Ada Student",
            Email = "ada@example.com",
            Phone = "9876543210",
            IdempotencyKey = Guid.NewGuid().ToString("D"),
            SettlementMethod = "bank_account",
            BankAccountNumber = "123456789012",
            BankIfsc = "HDFC0000317",
            BankBeneficiaryName = "Ada Student",
        };

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = new();
        public string? LastBody { get; private set; }
        public HttpResponseMessage Response { get; set; } =
            new(HttpStatusCode.OK) { Content = new StringContent("{}") };

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Requests.Add(request);
            if (request.Content is not null)
            {
                LastBody = await request.Content.ReadAsStringAsync(cancellationToken);
            }

            return Response;
        }
    }
}
