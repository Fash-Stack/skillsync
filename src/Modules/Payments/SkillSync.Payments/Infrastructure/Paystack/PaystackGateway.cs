using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SkillSync.Payments.Application;
using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Domain;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Infrastructure.Paystack;

internal sealed class PaystackGateway(
    HttpClient httpClient,
    IOptions<PaystackOptions> options,
    ILogger<PaystackGateway> logger)
    : IPaymentGateway
{
    private static readonly Action<ILogger, string, Guid, Exception?> TimedOut = LoggerMessage.Define<string, Guid>(
        LogLevel.Warning,
        new EventId(1, "PaystackInitializeTimedOut"),
        "Paystack initialize timed out for reference {Reference} on plan {PlanId}.");

    private static readonly Action<ILogger, string, Guid, Exception?> Unreachable = LoggerMessage.Define<string, Guid>(
        LogLevel.Warning,
        new EventId(2, "PaystackInitializeUnreachable"),
        "Paystack initialize could not be reached for reference {Reference} on plan {PlanId}.");

    private static readonly Action<ILogger, int, string, Guid, Exception?> Failed = LoggerMessage.Define<int, string, Guid>(
        LogLevel.Warning,
        new EventId(3, "PaystackInitializeFailed"),
        "Paystack initialize failed with status {StatusCode} for reference {Reference} on plan {PlanId}.");

    private static readonly Action<ILogger, string, Guid, Exception?> Unusable = LoggerMessage.Define<string, Guid>(
        LogLevel.Warning,
        new EventId(4, "PaystackInitializeUnusableResponse"),
        "Paystack initialize returned an unusable response for reference {Reference} on plan {PlanId}.");
    public async Task<Result<PaymentLink>> CreatePaymentLinkAsync(
        PaymentLinkRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TryToKobo(request.Amount, out var kobo))
        {
            return Result.Failure<PaymentLink>(
                PaymentsApplicationErrors.InvalidAmount);
        }

        var payload = new Dictionary<string, object?>
        {
            ["amount"] = kobo.ToString(CultureInfo.InvariantCulture),
            ["currency"] = request.Amount.Currency,
            ["email"] = request.Email,
            ["reference"] = request.Reference,
            ["metadata"] = new Dictionary<string, object?>
            {
                ["planId"] = request.PlanId,
                ["instalmentNumber"] = request.InstalmentNumber
            }
        };

        var callbackUrl = options.Value.CallbackUrl;

        if (!string.IsNullOrWhiteSpace(callbackUrl))
        {
            payload["callback_url"] = callbackUrl;
        }

        using var message = new HttpRequestMessage(
            HttpMethod.Post,
            "transaction/initialize")
        {
            Content = JsonContent.Create(payload)
        };

        message.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            options.Value.SecretKey);

        HttpResponseMessage response;

        try
        {
            response = await httpClient.SendAsync(
                message,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            TimedOut(logger, request.Reference, request.PlanId, null);

            return Result.Failure<PaymentLink>(
                PaymentsApplicationErrors.PaymentGatewayFailed);
        }
        catch (HttpRequestException)
        {
            Unreachable(logger, request.Reference, request.PlanId, null);

            return Result.Failure<PaymentLink>(
                PaymentsApplicationErrors.PaymentGatewayFailed);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                Failed(logger, (int)response.StatusCode, request.Reference, request.PlanId, null);

                return Result.Failure<PaymentLink>(
                    PaymentsApplicationErrors.PaymentGatewayFailed);
            }

            var body = await response.Content
                .ReadFromJsonAsync<PaystackInitializeResponse>(cancellationToken);

            if (body is not { Status: true, Data: not null } ||
                string.IsNullOrWhiteSpace(body.Data.AuthorizationUrl) ||
                string.IsNullOrWhiteSpace(body.Data.Reference))
            {
                Unusable(logger, request.Reference, request.PlanId, null);

                return Result.Failure<PaymentLink>(
                    PaymentsApplicationErrors.PaymentGatewayFailed);
            }

            return Result.Success(
                new PaymentLink(body.Data.AuthorizationUrl, body.Data.Reference));
        }
    }

    public WebhookSignatureResult VerifyWebhookSignature(
        byte[] rawBody,
        string? paystackSignature,
        string? legacySignature,
        DateTimeOffset nowUtc) =>
        PaystackSignatureVerifier.Verify(
            rawBody,
            paystackSignature,
            legacySignature,
            options.Value.WebhookSigningSecret,
            options.Value.SecretKey,
            nowUtc);

    private static bool TryToKobo(Money amount, out long kobo)
    {
        ArgumentNullException.ThrowIfNull(amount);

        var scaled = amount.Amount * 100m;

        if (scaled <= 0m || scaled > long.MaxValue)
        {
            kobo = 0;
            return false;
        }

        kobo = (long)decimal.Round(scaled, 0, MidpointRounding.AwayFromZero);

        return true;
    }
}
