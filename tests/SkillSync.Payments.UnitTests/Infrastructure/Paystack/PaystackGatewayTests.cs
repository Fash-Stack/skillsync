using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using SkillSync.Payments.Application;
using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Domain;
using SkillSync.Payments.Infrastructure.Paystack;

namespace SkillSync.Payments.UnitTests.Infrastructure.Paystack;

public class PaystackGatewayTests
{
    private static readonly Guid PlanId = Guid.NewGuid();

    [Fact]
    public async Task Sends_amount_in_kobo_with_metadata_and_bearer_token()
    {
        var handler = new StubHandler(SuccessResponse());
        var gateway = CreateGateway(handler);

        var result = await gateway.CreatePaymentLinkAsync(
            Request(amount: 500.25m),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("https://checkout.paystack.test/abc", result.Value.Url);
        Assert.Equal("ref-1", result.Value.Reference);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(
            "https://api.paystack.co/transaction/initialize",
            request.RequestUri!.ToString());
        Assert.Equal("Bearer", request.Authorization!.Scheme);
        Assert.Equal("sk_test_secret", request.Authorization.Parameter);
        Assert.Equal("application/json", request.ContentType);

        using var document = JsonDocument.Parse(request.Body!);
        var root = document.RootElement;

        Assert.Equal("50025", root.GetProperty("amount").GetString());
        Assert.Equal("NGN", root.GetProperty("currency").GetString());
        Assert.Equal("student@example.com", root.GetProperty("email").GetString());
        Assert.Equal("ref-1", root.GetProperty("reference").GetString());
        Assert.Equal(PlanId, root.GetProperty("metadata").GetProperty("planId").GetGuid());
        Assert.Equal(2, root.GetProperty("metadata").GetProperty("instalmentNumber").GetInt32());
        Assert.False(root.TryGetProperty("callback_url", out _));
    }

    [Fact]
    public async Task Includes_callback_url_when_configured()
    {
        var handler = new StubHandler(SuccessResponse());
        var gateway = CreateGateway(
            handler,
            new PaystackOptions
            {
                SecretKey = "sk_test_secret",
                CallbackUrl = "https://web.example.test/payments/callback"
            });

        var result = await gateway.CreatePaymentLinkAsync(
            Request(),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        using var document = JsonDocument.Parse(Assert.Single(handler.Requests).Body!);
        Assert.Equal(
            "https://web.example.test/payments/callback",
            document.RootElement.GetProperty("callback_url").GetString());
    }

    [Fact]
    public async Task Non_success_status_returns_gateway_failure()
    {
        var handler = new StubHandler(new HttpResponseMessage(HttpStatusCode.BadGateway)
        {
            Content = new StringContent(
                "{\"status\":false,\"message\":\"down\"}",
                Encoding.UTF8,
                "application/json")
        });
        var gateway = CreateGateway(handler);

        var result = await gateway.CreatePaymentLinkAsync(
            Request(),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.PaymentGatewayFailed, result.Error);
    }

    [Fact]
    public async Task Successful_http_with_unusable_body_returns_gateway_failure()
    {
        var handler = new StubHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                "{\"status\":false,\"message\":\"bad\",\"data\":null}",
                Encoding.UTF8,
                "application/json")
        });
        var gateway = CreateGateway(handler);

        var result = await gateway.CreatePaymentLinkAsync(
            Request(),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.PaymentGatewayFailed, result.Error);
    }

    [Fact]
    public async Task Network_timeout_returns_gateway_failure()
    {
        var handler = new StubHandler(() => throw new TaskCanceledException());
        var gateway = CreateGateway(handler);

        var result = await gateway.CreatePaymentLinkAsync(
            Request(),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.PaymentGatewayFailed, result.Error);
    }

    [Fact]
    public async Task Network_error_returns_gateway_failure()
    {
        var handler = new StubHandler(() => throw new HttpRequestException("offline"));
        var gateway = CreateGateway(handler);

        var result = await gateway.CreatePaymentLinkAsync(
            Request(),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.PaymentGatewayFailed, result.Error);
    }

    [Fact]
    public async Task Amount_outside_long_range_returns_invalid_amount()
    {
        var handler = new StubHandler(SuccessResponse());
        var gateway = CreateGateway(handler);

        var result = await gateway.CreatePaymentLinkAsync(
            Request(amount: 100_000_000_000_000_000m),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(PaymentsApplicationErrors.InvalidAmount, result.Error);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public void Valid_signing_secret_signature_is_accepted()
    {
        var gateway = CreateGateway(
            new StubHandler(SuccessResponse()),
            new PaystackOptions
            {
                SecretKey = "sk_test_secret",
                WebhookSigningSecret = "whsec_test_secret"
            });

        var rawBody = Encoding.UTF8.GetBytes("{\"event\":\"charge.success\"}");
        var now = DateTimeOffset.FromUnixTimeSeconds(1_760_270_400);
        var header = SigningHeader(rawBody, now.ToUnixTimeSeconds(), "whsec_test_secret");

        Assert.Equal(
            WebhookSignatureResult.Valid,
            gateway.VerifyWebhookSignature(rawBody, header, null, now));
    }

    private static string SigningHeader(byte[] rawBody, long timestamp, string secret)
    {
        var prefix = Encoding.UTF8.GetBytes(timestamp + ".");

        var payload = new byte[prefix.Length + rawBody.Length];

        prefix.CopyTo(payload, 0);
        rawBody.CopyTo(payload, prefix.Length);

        using var hmac = new System.Security.Cryptography.HMACSHA512(
            Encoding.UTF8.GetBytes(secret));

        var signature = hmac.ComputeHash(payload);

        return $"t={timestamp},v1=whk_test:{Convert.ToHexString(signature).ToLowerInvariant()}";
    }

    private static PaystackGateway CreateGateway(
        StubHandler handler,
        PaystackOptions? options = null)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.paystack.co/")
        };

        return new PaystackGateway(
            httpClient,
            Options.Create(options ?? new PaystackOptions
            {
                SecretKey = "sk_test_secret"
            }),
            NullLogger<PaystackGateway>.Instance);
    }

    private static PaymentLinkRequest Request(decimal amount = 100m) =>
        new(
            PlanId,
            Guid.NewGuid(),
            2,
            Money.Create(amount, "NGN"),
            "student@example.com",
            "ref-1");

    private static HttpResponseMessage SuccessResponse() =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(
                "{\"status\":true,\"message\":\"ok\",\"data\":{" +
                "\"authorization_url\":\"https://checkout.paystack.test/abc\"," +
                "\"access_code\":\"access\"," +
                "\"reference\":\"ref-1\"}}",
                Encoding.UTF8,
                "application/json")
        };

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpResponseMessage> _respond;

        public StubHandler(HttpResponseMessage response)
            : this(() => response)
        {
        }

        public StubHandler(Func<HttpResponseMessage> respond)
        {
            _respond = respond;
        }

        public List<CapturedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);

            Requests.Add(new CapturedRequest(
                request.Method,
                request.RequestUri,
                request.Headers.Authorization,
                request.Content?.Headers.ContentType?.MediaType,
                body));

            return _respond();
        }
    }

    private sealed record CapturedRequest(
        HttpMethod Method,
        Uri? RequestUri,
        AuthenticationHeaderValue? Authorization,
        string? ContentType,
        string? Body);
}
