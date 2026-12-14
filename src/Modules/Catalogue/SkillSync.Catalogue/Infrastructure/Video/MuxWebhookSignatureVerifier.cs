using System.Security.Cryptography;
using System.Text;

namespace SkillSync.Catalogue.Infrastructure.Video;

internal static class MuxWebhookSignatureVerifier
{
    // Mux retries deliveries for 24 hours, so signatures up to this old are accepted.
    public static readonly TimeSpan MaxTimestampAge = TimeSpan.FromHours(24);

    public static bool Verify(string signatureHeader, string body, string signingSecret)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) ||
            string.IsNullOrWhiteSpace(signingSecret))
        {
            return false;
        }

        if (!TryExtract(signatureHeader, "t", out var timestamp) ||
            !TryExtract(signatureHeader, "v1", out var signature))
        {
            return false;
        }

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(signingSecret));
        var expected = Convert.ToHexString(
            hmac.ComputeHash(Encoding.UTF8.GetBytes($"{timestamp}.{body}")));

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signature.ToUpperInvariant()));
    }

    public static bool TryGetTimestamp(string signatureHeader, out long unixSeconds)
    {
        unixSeconds = 0;

        return TryExtract(signatureHeader, "t", out var timestamp) &&
               long.TryParse(timestamp, out unixSeconds);
    }

    private static bool TryExtract(string header, string key, out string value)
    {
        value = string.Empty;

        foreach (var part in header.Split(','))
        {
            var pair = part.Split('=', 2);

            if (pair.Length == 2 &&
                pair[0].Trim().Equals(key, StringComparison.Ordinal))
            {
                value = pair[1].Trim();
                return value.Length > 0;
            }
        }

        return false;
    }
}
