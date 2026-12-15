using System.Security.Cryptography;
using System.Text;

using SkillSync.Payments.Application.Abstractions;
using SkillSync.Payments.Infrastructure.Paystack;

namespace SkillSync.Payments.UnitTests.Infrastructure.Paystack;

public class PaystackSignatureVerifierTests
{
    private const string SigningSecret = "whsec_test_secret";
    private const string SecretKey = "sk_test_secret";

    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_760_270_400);
    private static readonly byte[] RawBody = Encoding.UTF8.GetBytes("{\"event\":\"charge.success\",\"data\":{}}");

    private static string Sign(long timestamp, string secret, byte[] rawBody)
    {
        var prefix = Encoding.UTF8.GetBytes(timestamp + ".");

        var payload = new byte[prefix.Length + rawBody.Length];

        prefix.CopyTo(payload, 0);
        rawBody.CopyTo(payload, prefix.Length);

        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(secret));

        var signature = hmac.ComputeHash(payload);

        return Convert.ToHexString(signature).ToLowerInvariant();
    }

    private static string Header(long timestamp, string secret) =>
        $"t={timestamp},v1=whk_1:{Sign(timestamp, secret, RawBody)}";

    private static WebhookSignatureResult VerifySigningSecret(string? header) =>
        PaystackSignatureVerifier.Verify(
            RawBody,
            header,
            null,
            SigningSecret,
            SecretKey,
            Now);

    [Fact]
    public void Valid_signing_secret_signature_passes()
    {
        var result = VerifySigningSecret(Header(Now.ToUnixTimeSeconds(), SigningSecret));

        Assert.Equal(WebhookSignatureResult.Valid, result);
    }

    [Fact]
    public void Docs_example_header_shape_is_accepted()
    {
        var timestamp = Now.ToUnixTimeSeconds();
        var signature = Sign(timestamp, SigningSecret, RawBody);
        var header = $"t={timestamp},v1=whk_3f9a1c2e:{signature}";

        var result = PaystackSignatureVerifier.Verify(
            RawBody,
            header,
            null,
            SigningSecret,
            SecretKey,
            Now);

        Assert.Equal(WebhookSignatureResult.Valid, result);
    }

    [Fact]
    public void Bad_signature_fails()
    {
        var badHex = new string('a', 128);

        var result = VerifySigningSecret($"t={Now.ToUnixTimeSeconds()},v1=whk_1:{badHex}");

        Assert.Equal(WebhookSignatureResult.NoMatchingSignature, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_header_fails(string? header)
    {
        var result = VerifySigningSecret(header);

        Assert.Equal(WebhookSignatureResult.MissingHeader, result);
    }

    [Theory]
    [InlineData("not-a-signature")]
    [InlineData("t=abc,v1=whk_1::")]
    [InlineData("t=1,t=2,v1=whk_1:")]
    [InlineData("t=1760270400")]
    public void Malformed_header_fails(string header)
    {
        var result = VerifySigningSecret(header);

        Assert.Equal(WebhookSignatureResult.MalformedHeader, result);
    }

    [Theory]
    [InlineData(-301)]
    [InlineData(301)]
    public void Old_or_future_timestamp_fails(long offsetSeconds)
    {
        var timestamp = Now.ToUnixTimeSeconds() + offsetSeconds;

        var result = VerifySigningSecret(Header(timestamp, SigningSecret));

        Assert.Equal(WebhookSignatureResult.TimestampTooOld, result);
    }

    [Fact]
    public void Timestamp_at_tolerance_boundary_passes()
    {
        var timestamp = Now.ToUnixTimeSeconds() - 300;

        var result = VerifySigningSecret(Header(timestamp, SigningSecret));

        Assert.Equal(WebhookSignatureResult.Valid, result);
    }

    [Fact]
    public void Rotation_second_v1_value_passes()
    {
        var badHex = new string('b', 128);
        var header =
            $"t={Now.ToUnixTimeSeconds()},v1=whk_old:{badHex}," +
            $"v1=whk_new:{Sign(Now.ToUnixTimeSeconds(), SigningSecret, RawBody)}";

        var result = VerifySigningSecret(header);

        Assert.Equal(WebhookSignatureResult.Valid, result);
    }

    [Fact]
    public void Signing_secret_mode_rejects_legacy_only_header()
    {
        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(SecretKey));
        var legacy = Convert.ToHexString(hmac.ComputeHash(RawBody)).ToLowerInvariant();

        var result = PaystackSignatureVerifier.Verify(
            RawBody,
            null,
            legacy,
            SigningSecret,
            SecretKey,
            Now);

        Assert.Equal(WebhookSignatureResult.MissingHeader, result);
    }

    [Fact]
    public void Legacy_signature_passes_when_no_signing_secret()
    {
        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(SecretKey));
        var legacy = Convert.ToHexString(hmac.ComputeHash(RawBody)).ToLowerInvariant();

        var result = PaystackSignatureVerifier.Verify(
            RawBody,
            null,
            legacy,
            null,
            SecretKey,
            Now);

        Assert.Equal(WebhookSignatureResult.Valid, result);
    }

    [Fact]
    public void Legacy_bad_signature_fails()
    {
        var result = PaystackSignatureVerifier.Verify(
            RawBody,
            null,
            new string('c', 128),
            null,
            SecretKey,
            Now);

        Assert.Equal(WebhookSignatureResult.NoMatchingSignature, result);
    }

    [Fact]
    public void Legacy_missing_header_fails()
    {
        var result = PaystackSignatureVerifier.Verify(
            RawBody,
            null,
            null,
            null,
            SecretKey,
            Now);

        Assert.Equal(WebhookSignatureResult.MissingHeader, result);
    }

    [Fact]
    public void No_secrets_configured_fails()
    {
        var result = PaystackSignatureVerifier.Verify(
            RawBody,
            Header(Now.ToUnixTimeSeconds(), SigningSecret),
            new string('d', 128),
            null,
            null,
            Now);

        Assert.Equal(WebhookSignatureResult.NoMatchingSignature, result);
    }

    [Fact]
    public void Tampered_body_fails()
    {
        var header = Header(Now.ToUnixTimeSeconds(), SigningSecret);
        var tampered = Encoding.UTF8.GetBytes("{\"event\":\"charge.failed\"}");

        var result = PaystackSignatureVerifier.Verify(
            tampered,
            header,
            null,
            SigningSecret,
            SecretKey,
            Now);

        Assert.Equal(WebhookSignatureResult.NoMatchingSignature, result);
    }
}
