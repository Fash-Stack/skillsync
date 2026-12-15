using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using SkillSync.Payments.Application.Abstractions;

namespace SkillSync.Payments.Infrastructure.Paystack;

internal static class PaystackSignatureVerifier
{
    private const long ToleranceSeconds = 300;

    public static WebhookSignatureResult Verify(
        byte[] rawBody,
        string? paystackSignature,
        string? legacySignature,
        string? signingSecret,
        string? secretKey,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(rawBody);

        if (!string.IsNullOrWhiteSpace(signingSecret))
        {
            return VerifySigningSecret(rawBody, paystackSignature, signingSecret, nowUtc);
        }

        if (string.IsNullOrWhiteSpace(secretKey))
        {
            return WebhookSignatureResult.NoMatchingSignature;
        }

        return VerifyLegacy(rawBody, legacySignature, secretKey);
    }

    internal static WebhookSignatureResult VerifySigningSecret(
        byte[] rawBody,
        string? header,
        string secret,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(rawBody);
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);

        if (string.IsNullOrWhiteSpace(header))
        {
            return WebhookSignatureResult.MissingHeader;
        }

        string? timestampText = null;
        long timestamp = 0;
        var signatures = new List<byte[]>();

        foreach (var part in header.Split(','))
        {
            var equalsIndex = part.IndexOf('=');

            if (equalsIndex < 0)
            {
                continue;
            }

            var key = part[..equalsIndex].Trim();
            var value = part[(equalsIndex + 1)..].Trim();

            if (key == "t")
            {
                if (timestampText is not null ||
                    !IsAllDigits(value) ||
                    !long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out timestamp))
                {
                    return WebhookSignatureResult.MalformedHeader;
                }

                timestampText = value;
            }
            else if (key == "v1")
            {
                var colonIndex = value.IndexOf(':');

                if (colonIndex < 0)
                {
                    continue;
                }

                var hex = value[(colonIndex + 1)..];

                if (TryDecodeSha512Hex(hex, out var decoded))
                {
                    signatures.Add(decoded);
                }
            }
        }

        if (timestampText is null || signatures.Count == 0)
        {
            return WebhookSignatureResult.MalformedHeader;
        }

        var nowUnix = nowUtc.ToUnixTimeSeconds();

        if (Math.Abs(nowUnix - timestamp) > ToleranceSeconds)
        {
            return WebhookSignatureResult.TimestampTooOld;
        }

        var prefix = Encoding.UTF8.GetBytes(timestampText + ".");

        var payload = new byte[prefix.Length + rawBody.Length];

        prefix.CopyTo(payload, 0);
        rawBody.CopyTo(payload, prefix.Length);

        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(secret));

        var expected = hmac.ComputeHash(payload);

        foreach (var signature in signatures)
        {
            if (CryptographicOperations.FixedTimeEquals(expected, signature))
            {
                return WebhookSignatureResult.Valid;
            }
        }

        return WebhookSignatureResult.NoMatchingSignature;
    }

    internal static WebhookSignatureResult VerifyLegacy(
        byte[] rawBody,
        string? header,
        string secretKey)
    {
        ArgumentNullException.ThrowIfNull(rawBody);
        ArgumentException.ThrowIfNullOrWhiteSpace(secretKey);

        if (string.IsNullOrWhiteSpace(header))
        {
            return WebhookSignatureResult.MissingHeader;
        }

        if (!TryDecodeSha512Hex(header.Trim(), out var received))
        {
            return WebhookSignatureResult.MalformedHeader;
        }

        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(secretKey));

        var expected = hmac.ComputeHash(rawBody);

        return CryptographicOperations.FixedTimeEquals(expected, received)
            ? WebhookSignatureResult.Valid
            : WebhookSignatureResult.NoMatchingSignature;
    }

    private static bool IsAllDigits(string value) =>
        value.Length > 0 && value.All(character => character is >= '0' and <= '9');

    private static bool TryDecodeSha512Hex(string hex, out byte[] decoded)
    {
        decoded = [];

        if (hex.Length != 128)
        {
            return false;
        }

        try
        {
            decoded = Convert.FromHexString(hex);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
