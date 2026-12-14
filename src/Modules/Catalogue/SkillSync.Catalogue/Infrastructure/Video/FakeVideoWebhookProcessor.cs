using System.Text.Json;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Infrastructure.Video;

// Dev/test counterpart of MuxWebhookProcessor: accepts any signature and reads
// a simple JSON body. New shape:
// { "action": "asset_created"|"ready"|"failed", "lessonId": "...",
//   "uploadId": "...", "assetId": "...", "playbackId": "...",
//   "lengthSeconds": 90, "sizeBytes": 4096 }
// Legacy shape { "assetId": "<guid>", ... } is also accepted.
internal sealed class FakeVideoWebhookProcessor : IVideoWebhookProcessor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task<Result<VideoWebhookEvent>> ProcessAsync(
        string signatureHeader,
        string body,
        CancellationToken cancellationToken)
    {
        FakeWebhookPayload? payload;

        try
        {
            payload = JsonSerializer.Deserialize<FakeWebhookPayload>(body, JsonOptions);
        }
        catch (JsonException)
        {
            return Task.FromResult(Result.Failure<VideoWebhookEvent>(CatalogueErrors.InvalidWebhookPayload));
        }

        if (payload is null)
            return Task.FromResult(Result.Failure<VideoWebhookEvent>(CatalogueErrors.InvalidWebhookPayload));

        var lessonId = payload.LessonId;
        var assetId = !string.IsNullOrWhiteSpace(payload.AssetId)
            ? payload.AssetId
            : payload.LegacyAssetId is { } legacy && legacy != Guid.Empty
                ? legacy.ToString("D")
                : null;

        // Legacy tests used assetId == lessonId; keep that mapping working.
        lessonId ??= payload.LegacyAssetId is { } l && l != Guid.Empty ? l : null;

        if (lessonId is null &&
            string.IsNullOrWhiteSpace(payload.UploadId) &&
            string.IsNullOrWhiteSpace(assetId))
        {
            return Task.FromResult(Result.Failure<VideoWebhookEvent>(CatalogueErrors.VideoNotFound));
        }

        var action = payload.Action?.ToLowerInvariant() switch
        {
            "ready" => VideoWebhookAction.Ready,
            "failed" => VideoWebhookAction.Failed,
            "asset_created" or "assetcreated" or "created" => VideoWebhookAction.AssetCreated,
            _ => VideoWebhookAction.None
        };

        var @event = new VideoWebhookEvent(
            action,
            lessonId,
            string.IsNullOrWhiteSpace(payload.UploadId) ? null : payload.UploadId,
            assetId,
            string.IsNullOrWhiteSpace(payload.PlaybackId) ? null : payload.PlaybackId,
            payload.LengthSeconds,
            payload.SizeBytes);

        return Task.FromResult(Result.Success(@event));
    }

    private sealed record FakeWebhookPayload(
        string? Action,
        Guid? LessonId,
        string? UploadId,
        string? AssetId,
        string? PlaybackId,
        int? LengthSeconds,
        long? SizeBytes,
        Guid? LegacyAssetId = null)
    {
        // System.Text.Json binds "assetId" to AssetId (string) first; a Guid
        // in that field still deserializes as its text form.
    }
}
