using System.Globalization;
using System.Text.Json;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using SkillSync.Payments.Application;
using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Application.RecordPayment;
using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Payments.Endpoints;

internal static class PaystackWebhookEndpoint
{
    private const int MaxBodyBytes = 1_000_000;

    private static readonly Action<ILogger, string, Exception?> InvalidSignature = LoggerMessage.Define<string>(
        LogLevel.Warning,
        new EventId(1, "PaystackWebhookInvalidSignature"),
        "Paystack webhook signature verification failed: {Reason}.");

    private static readonly Action<ILogger, string, string, Exception?> Ignored = LoggerMessage.Define<string, string>(
        LogLevel.Warning,
        new EventId(2, "PaystackWebhookIgnored"),
        "Paystack webhook ignored for reference {Reference}: {Reason}.");

    private static readonly Action<ILogger, string, string, Exception?> UnusablePayment = LoggerMessage.Define<string, string>(
        LogLevel.Error,
        new EventId(3, "PaystackWebhookUnusablePayment"),
        "Paystack webhook payment could not be used for reference {Reference}: {Reason}.");

    internal static void MapPaystackWebhookEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/webhooks/paystack", HandleAsync)
            .AllowAnonymous()
            .RequireRateLimiting(PaymentsModule.WebhookRateLimitPolicy)
            .WithName("PaystackWebhook");
    }

    private static async Task<IResult> HandleAsync(
        HttpContext httpContext,
        IPaymentGateway paymentGateway,
        ICommandHandler<RecordPaymentCommand> handler,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var request = httpContext.Request;

        var logger = httpContext.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("SkillSync.Payments.Endpoints.PaystackWebhook");
        if (request.ContentLength > MaxBodyBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var rawBody = await ReadBodyAsync(request, cancellationToken);

        if (rawBody is null)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var signatureResult = paymentGateway.VerifyWebhookSignature(
            rawBody,
            HeaderValue(request, "Paystack-Signature"),
            HeaderValue(request, "X-Paystack-Signature"),
            timeProvider.GetUtcNow());

        if (signatureResult != WebhookSignatureResult.Valid)
        {
            InvalidSignature(logger, DescribeSignatureFailure(signatureResult), null);

            return Results.StatusCode(StatusCodes.Status401Unauthorized);
        }

        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(rawBody);
        }
        catch (JsonException)
        {
            Ignored(logger, string.Empty, "invalid-json", null);

            return Results.Ok();
        }

        using (document)
        {
            var root = document.RootElement;

            var eventName = GetString(root, "event");

            if (!string.Equals(eventName, "charge.success", StringComparison.Ordinal))
            {
                return Results.Ok();
            }

            if (!root.TryGetProperty("data", out var data) ||
                data.ValueKind != JsonValueKind.Object)
            {
                Ignored(logger, string.Empty, "missing-data", null);

                return Results.Ok();
            }

            var reference = GetString(data, "reference") ?? string.Empty;

            if (!string.Equals(GetString(data, "status"), "success", StringComparison.Ordinal))
            {
                Ignored(logger, reference, "status-not-success", null);

                return Results.Ok();
            }

            if (reference.Length == 0)
            {
                Ignored(logger, reference, "missing-reference", null);

                return Results.Ok();
            }

            if (reference.Length > 200)
            {
                UnusablePayment(logger, reference, "reference-too-long", null);

                return Results.Ok();
            }

            if (!TryGetMetadata(data, out var planId, out var instalmentNumber))
            {
                Ignored(logger, reference, "missing-metadata", null);

                return Results.Ok();
            }

            if (!TryGetInt64(data, "amount", out var amountKobo) || amountKobo <= 0)
            {
                UnusablePayment(logger, reference, "invalid-amount", null);

                return Results.Ok();
            }

            var requestedKobo = TryGetInt64(data, "requested_amount", out var requested) && requested > 0
                ? requested
                : amountKobo;

            var currency = GetString(data, "currency") ?? string.Empty;

            var result = await handler.Handle(
                new RecordPaymentCommand(
                    planId,
                    instalmentNumber,
                    requestedKobo / 100m,
                    amountKobo / 100m,
                    currency,
                    reference),
                cancellationToken);

            if (result.IsSuccess)
            {
                return Results.Ok();
            }

            if (result.Error == PaymentsApplicationErrors.SaveConflict ||
                result.Error == PaymentsApplicationErrors.TemporaryError)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            return Results.StatusCode(StatusCodes.Status500InternalServerError);
        }
    }

    private static string DescribeSignatureFailure(WebhookSignatureResult result) =>
        result switch
        {
            WebhookSignatureResult.MissingHeader => "no signature header",
            WebhookSignatureResult.MalformedHeader => "malformed header",
            WebhookSignatureResult.TimestampTooOld => "timestamp too old",
            _ => "no matching signature"
        };

    private static async Task<byte[]?> ReadBodyAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];

        int read;

        while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBodyBytes)
            {
                return null;
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return buffer.ToArray();
    }

    private static string? HeaderValue(HttpRequest request, string name)
    {
        if (!request.Headers.TryGetValue(name, out var values) || values.Count == 0)
        {
            return null;
        }

        var parts = new List<string>();

        foreach (var value in values)
        {
            if (value is not null)
            {
                parts.Add(value);
            }
        }

        return parts.Count == 0 ? null : string.Join(",", parts);
    }

    private static string? GetString(JsonElement element, string property)
    {
        return element.ValueKind == JsonValueKind.Object &&
               element.TryGetProperty(property, out var value) &&
               value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static bool TryGetInt64(JsonElement element, string property, out long value)
    {
        value = 0;

        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty(property, out var propertyValue))
        {
            return false;
        }

        if (propertyValue.ValueKind == JsonValueKind.Number)
        {
            return propertyValue.TryGetInt64(out value);
        }

        return propertyValue.ValueKind == JsonValueKind.String &&
               long.TryParse(
                   propertyValue.GetString(),
                   NumberStyles.Integer,
                   CultureInfo.InvariantCulture,
                   out value);
    }

    private static bool TryGetMetadata(JsonElement data, out Guid planId, out int instalmentNumber)
    {
        planId = Guid.Empty;
        instalmentNumber = 0;

        if (!data.TryGetProperty("metadata", out var metadata))
        {
            return false;
        }

        JsonElement metadataObject;

        if (metadata.ValueKind == JsonValueKind.Object)
        {
            metadataObject = metadata;
        }
        else if (metadata.ValueKind == JsonValueKind.String)
        {
            var metadataText = metadata.GetString();

            if (string.IsNullOrWhiteSpace(metadataText))
            {
                return false;
            }

            try
            {
                using var metadataDocument = JsonDocument.Parse(metadataText);

                return TryReadMetadataFields(metadataDocument.RootElement.Clone(), out planId, out instalmentNumber);
            }
            catch (JsonException)
            {
                return false;
            }
        }
        else
        {
            return false;
        }

        return TryReadMetadataFields(metadataObject, out planId, out instalmentNumber);
    }

    private static bool TryReadMetadataFields(
        JsonElement metadata,
        out Guid planId,
        out int instalmentNumber)
    {
        planId = Guid.Empty;
        instalmentNumber = 0;

        if (metadata.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var planIdText = GetString(metadata, "planId") ?? GetString(metadata, "PlanId");

        if (planIdText is null || !Guid.TryParse(planIdText, out planId) || planId == Guid.Empty)
        {
            return false;
        }

        if (TryGetInt64(metadata, "instalmentNumber", out var number) || TryGetInt64(metadata, "InstalmentNumber", out number))
        {
            if (number is >= 1 and <= int.MaxValue)
            {
                instalmentNumber = (int)number;
                return true;
            }
        }

        return false;
    }
}
