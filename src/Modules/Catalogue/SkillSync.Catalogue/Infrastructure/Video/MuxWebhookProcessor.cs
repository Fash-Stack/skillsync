using System.Text.Json;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Infrastructure.Video;

internal sealed class MuxWebhookProcessor(
    IOptions<VideoOptions> options,
    ILogger<MuxWebhookProcessor> logger,
    TimeProvider timeProvider) : IVideoWebhookProcessor
{
    private static readonly Action<ILogger, long, Exception?> StaleTimestamp = LoggerMessage.Define<long>(
        LogLevel.Warning,
        new EventId(1, "MuxWebhookStaleTimestamp"),
        "Mux webhook rejected: timestamp is {AgeSeconds}s old, over the 24 hour limit.");

    public Task<Result<VideoWebhookEvent>> ProcessAsync(
        string signatureHeader,
        string body,
        CancellationToken cancellationToken)
    {
        if (!MuxWebhookSignatureVerifier.Verify(signatureHeader, body, options.Value.WebhookSigningSecret))
            return Task.FromResult(Result.Failure<VideoWebhookEvent>(CatalogueErrors.InvalidWebhookSignature));

        if (IsOlderThanAllowed(signatureHeader))
            return Task.FromResult(Result.Failure<VideoWebhookEvent>(CatalogueErrors.InvalidWebhookSignature));

        MuxWebhookPayload? payload;

        try
        {
            payload = JsonSerializer.Deserialize<MuxWebhookPayload>(body, MuxJson.Options);
        }
        catch (JsonException)
        {
            return Task.FromResult(Result.Failure<VideoWebhookEvent>(CatalogueErrors.InvalidWebhookPayload));
        }

        if (payload?.Type is null || payload.Data is null)
            return Task.FromResult(Result.Failure<VideoWebhookEvent>(CatalogueErrors.InvalidWebhookPayload));

        var data = payload.Data;
        var lessonId = Guid.TryParse(data.Passthrough, out var parsed) ? parsed : (Guid?)null;
        var playbackId = data.PlaybackIds?.FirstOrDefault()?.Id;

        VideoWebhookEvent @event = payload.Type switch
        {
            "video.upload.asset_created" => new VideoWebhookEvent(
                VideoWebhookAction.AssetCreated,
                lessonId,
                data.Id,
                data.AssetId,
                playbackId,
                null,
                null),
            // Mux does not expose a reliable stored size here, so size stays null.
            // Asset events from a direct upload carry the upload_id, which lets
            // the handler reject events that belong to an older upload.
            "video.asset.ready" => new VideoWebhookEvent(
                VideoWebhookAction.Ready,
                lessonId,
                data.UploadId,
                data.Id,
                playbackId,
                (int)Math.Round(data.Duration ?? 0),
                null),
            "video.asset.errored" => new VideoWebhookEvent(
                VideoWebhookAction.Failed,
                lessonId,
                data.UploadId,
                data.Id,
                playbackId,
                null,
                null),
            "video.upload.errored" => new VideoWebhookEvent(
                VideoWebhookAction.Failed,
                lessonId,
                data.Id,
                data.AssetId,
                null,
                null,
                null),
            _ => new VideoWebhookEvent(VideoWebhookAction.None, null, null, null, null, null, null)
        };

        return Task.FromResult(Result.Success(@event));
    }

    private bool IsOlderThanAllowed(string signatureHeader)
    {
        if (!MuxWebhookSignatureVerifier.TryGetTimestamp(signatureHeader, out var unixSeconds))
            return true;

        var age = timeProvider.GetUtcNow() - DateTimeOffset.FromUnixTimeSeconds(unixSeconds);

        if (age > MuxWebhookSignatureVerifier.MaxTimestampAge ||
            age < -MuxWebhookSignatureVerifier.MaxTimestampAge)
        {
            StaleTimestamp(logger, (long)age.TotalSeconds, null);
            return true;
        }

        return false;
    }

    private static class MuxJson
    {
        public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        };
    }

    private sealed record MuxWebhookPayload(string? Type, MuxWebhookData? Data);

    private sealed record MuxWebhookData(
        string? Id,
        string? AssetId,
        string? UploadId,
        string? Passthrough,
        double? Duration,
        List<MuxPlaybackId>? PlaybackIds);

    private sealed record MuxPlaybackId(string? Id);
}
