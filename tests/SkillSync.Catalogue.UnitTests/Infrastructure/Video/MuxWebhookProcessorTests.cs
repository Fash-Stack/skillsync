using System.Security.Cryptography;
using System.Text;

using Microsoft.Extensions.Options;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;
using SkillSync.Catalogue.Infrastructure.Video;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Infrastructure.Video;

public class MuxWebhookProcessorTests
{
    private const string Secret = "0123456789abcdef";

    [Fact]
    public void Verify_WithValidSignature_ReturnsTrue()
    {
        var body = "{}";
        var header = $"t=1234567890,v1={Sign(body)}";

        var result = MuxWebhookSignatureVerifier.Verify(header, body, Secret);

        Assert.True(result);
    }

    [Fact]
    public void Verify_WithWrongSignature_ReturnsFalse()
    {
        var header = $"t=1234567890,v1={Convert.ToHexString(new byte[] { 1, 2, 3 })}";

        var result = MuxWebhookSignatureVerifier.Verify(header, "{}", Secret);

        Assert.False(result);
    }

    [Fact]
    public void Verify_WithMissingHeader_ReturnsFalse()
    {
        var result = MuxWebhookSignatureVerifier.Verify(string.Empty, "{}", Secret);

        Assert.False(result);
    }

    [Fact]
    public void Verify_WithMalformedHeader_ReturnsFalse()
    {
        var result = MuxWebhookSignatureVerifier.Verify("t=123", "{}", Secret);

        Assert.False(result);
    }

    [Fact]
    public async Task ProcessAsync_WithWrongSignature_ReturnsInvalidWebhookSignature()
    {
        var processor = CreateProcessor();

        var result = await processor.ProcessAsync(
            "t=1234567890,v1=deadbeef",
            "{}",
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidWebhookSignature, result.Error);
    }

    [Fact]
    public async Task ProcessAsync_WithValidSignatureAndReadyEvent_ReturnsReadyEvent()
    {
        var body = """{"type":"video.asset.ready","data":{"id":"abc123","duration":12.5}}""";
        var processor = CreateProcessor();

        var result = await processor.ProcessAsync(
            $"t=1234567890,v1={Sign(body)}",
            body,
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var @event = result.Value;
        Assert.Equal(VideoWebhookAction.Ready, @event.Action);
        Assert.NotEqual(Guid.Empty, @event.AssetId);
        Assert.Equal(12, @event.LengthSeconds);
    }

    private static MuxWebhookProcessor CreateProcessor() =>
        new(Options.Create(new VideoOptions { WebhookSigningSecret = Secret }));

    private static string Sign(string body)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(Secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes($"1234567890.{body}"));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
