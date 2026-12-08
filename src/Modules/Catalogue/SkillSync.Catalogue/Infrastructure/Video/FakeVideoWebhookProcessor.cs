using System.Text.Json;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Infrastructure.Video;

// Dev/test counterpart of MuxWebhookProcessor: accepts any signature and reads
// a simple JSON body { "assetId", "action": "ready"|"failed", "lengthSeconds", "sizeBytes" }.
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
            payload = null;
        }

        if (payload?.AssetId is null ||
            payload.AssetId == Guid.Empty)
        {
            return Task.FromResult(Result.Failure<VideoWebhookEvent>(CatalogueErrors.VideoNotFound));
        }

        var action = payload.Action?.ToLowerInvariant() switch
        {
            "ready" => VideoWebhookAction.Ready,
            "failed" => VideoWebhookAction.Failed,
            _ => VideoWebhookAction.None
        };

        var @event = new VideoWebhookEvent(
            action,
            payload.AssetId.Value,
            payload.LengthSeconds ?? 0,
            payload.SizeBytes ?? 0);

        return Task.FromResult(Result.Success(@event));
    }

    private sealed record FakeWebhookPayload(
        Guid? AssetId,
        string? Action,
        int? LengthSeconds,
        long? SizeBytes);
}
