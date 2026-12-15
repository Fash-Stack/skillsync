using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;
using SkillSync.Catalogue.Infrastructure.Video;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Infrastructure.Video;

public class MuxWebhookProcessorTests
{
    private const string Secret = "0123456789abcdef";
    private const string Timestamp = "1234567890";

    [Fact]
    public void Verify_WithValidSignature_ReturnsTrue()
    {
        var body = "{}";
        var header = $"t={Timestamp},v1={Sign(body)}";

        var result = MuxWebhookSignatureVerifier.Verify(header, body, Secret);

        Assert.True(result);
    }

    [Fact]
    public void Verify_WithWrongSignature_ReturnsFalse()
    {
        var header = $"t={Timestamp},v1={Convert.ToHexString(new byte[] { 1, 2, 3 })}";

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
    public async Task ProcessAsync_WithValidSignatureAndReadyEvent_ReturnsReadyEventWithRealIds()
    {
        var lessonId = Guid.NewGuid();
        var body = $$$"""{"type":"video.asset.ready","data":{"id":"asset123","passthrough":"{{{lessonId}}}","duration":12.5,"playback_ids":[{"id":"playback123","policy":"public"}]}}""";
        var processor = CreateProcessor();

        var result = await processor.ProcessAsync(HeaderFor(body), body, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var @event = result.Value;
        Assert.Equal(VideoWebhookAction.Ready, @event.Action);
        Assert.Equal(lessonId, @event.LessonId);
        Assert.Equal("asset123", @event.AssetId);
        Assert.Equal("playback123", @event.PlaybackId);
        Assert.Equal(12, @event.LengthSeconds);
        Assert.Null(@event.SizeBytes);
    }

    [Fact]
    public async Task ProcessAsync_WithAssetReadyEvent_KeepsTheUploadId()
    {
        var lessonId = Guid.NewGuid();
        var body = $$$"""{"type":"video.asset.ready","data":{"id":"asset123","upload_id":"upload123","passthrough":"{{{lessonId}}}","duration":12.5,"playback_ids":[{"id":"playback123","policy":"public"}]}}""";
        var processor = CreateProcessor();

        var result = await processor.ProcessAsync(HeaderFor(body), body, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoWebhookAction.Ready, result.Value.Action);
        Assert.Equal("upload123", result.Value.UploadId);
        Assert.Equal("asset123", result.Value.AssetId);
    }

    [Fact]
    public async Task ProcessAsync_WithAssetCreatedEvent_ReturnsAssetCreatedWithUploadAndAssetIds()
    {
        var lessonId = Guid.NewGuid();
        var body = $$$"""{"type":"video.upload.asset_created","data":{"id":"upload123","asset_id":"asset123","passthrough":"{{{lessonId}}}"}}""";
        var processor = CreateProcessor();

        var result = await processor.ProcessAsync(HeaderFor(body), body, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoWebhookAction.AssetCreated, result.Value.Action);
        Assert.Equal(lessonId, result.Value.LessonId);
        Assert.Equal("upload123", result.Value.UploadId);
        Assert.Equal("asset123", result.Value.AssetId);
    }

    [Fact]
    public async Task ProcessAsync_WithAssetErroredEvent_ReturnsFailedEvent()
    {
        var lessonId = Guid.NewGuid();
        var body = $$$"""{"type":"video.asset.errored","data":{"id":"asset123","passthrough":"{{{lessonId}}}"}}""";
        var processor = CreateProcessor();

        var result = await processor.ProcessAsync(HeaderFor(body), body, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoWebhookAction.Failed, result.Value.Action);
        Assert.Equal("asset123", result.Value.AssetId);
        Assert.Equal(lessonId, result.Value.LessonId);
    }

    [Fact]
    public async Task ProcessAsync_WithUnknownEvent_ReturnsNone()
    {
        var body = """{"type":"video.asset.created","data":{"id":"asset123"}}""";
        var processor = CreateProcessor();

        var result = await processor.ProcessAsync(HeaderFor(body), body, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoWebhookAction.None, result.Value.Action);
    }

    [Fact]
    public async Task ProcessAsync_WithMalformedPayload_ReturnsInvalidWebhookPayload()
    {
        var body = "not-json";
        var processor = CreateProcessor();

        var result = await processor.ProcessAsync(HeaderFor(body), body, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidWebhookPayload, result.Error);
    }

    [Fact]
    public async Task ProcessAsync_WithTimestamp23HoursOld_StillAccepts()
    {
        var now = DateTimeOffset.UtcNow;
        var body = """{"type":"video.asset.errored","data":{"id":"asset123"}}""";
        var processor = CreateProcessor(new TestTimeProvider(now));

        var result = await processor.ProcessAsync(
            HeaderFor(body, now.AddHours(-23)), body, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoWebhookAction.Failed, result.Value.Action);
    }

    [Fact]
    public async Task ProcessAsync_WithTimestamp25HoursOld_ReturnsInvalidWebhookSignature()
    {
        var now = DateTimeOffset.UtcNow;
        var body = """{"type":"video.asset.errored","data":{"id":"asset123"}}""";
        var processor = CreateProcessor(new TestTimeProvider(now));

        var result = await processor.ProcessAsync(
            HeaderFor(body, now.AddHours(-25)), body, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidWebhookSignature, result.Error);
    }

    private static MuxWebhookProcessor CreateProcessor() => CreateProcessor(TimeProvider.System);

    private static MuxWebhookProcessor CreateProcessor(TimeProvider timeProvider) =>
        new(
            Options.Create(new VideoOptions { WebhookSigningSecret = Secret }),
            NullLogger<MuxWebhookProcessor>.Instance,
            timeProvider);

    private static string HeaderFor(string body)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        return $"t={timestamp},v1={Sign(body, timestamp)}";
    }

    private static string HeaderFor(string body, DateTimeOffset signedAt)
    {
        var timestamp = signedAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        return $"t={timestamp},v1={Sign(body, timestamp)}";
    }

    private static string Sign(string body) => Sign(body, Timestamp);

    private static string Sign(string body, string timestamp)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(Secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes($"{timestamp}.{body}"));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
