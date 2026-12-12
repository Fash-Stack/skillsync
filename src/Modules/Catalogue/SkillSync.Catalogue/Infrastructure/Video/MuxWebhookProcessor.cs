using System.Text.Json;

using Microsoft.Extensions.Options;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Infrastructure.Video;

internal sealed class MuxWebhookProcessor(
    IOptions<VideoOptions> options) : IVideoWebhookProcessor
{
    public Task<Result<VideoWebhookEvent>> ProcessAsync(
        string signatureHeader,
        string body,
        CancellationToken cancellationToken)
    {
        if (!MuxWebhookSignatureVerifier.Verify(signatureHeader, body, options.Value.WebhookSigningSecret))
            return Task.FromResult(Result.Failure<VideoWebhookEvent>(CatalogueErrors.InvalidWebhookSignature));

        MuxWebhookPayload? payload;

        try
        {
            payload = JsonSerializer.Deserialize<MuxWebhookPayload>(body, MuxJson.Options);
        }
        catch (JsonException)
        {
            payload = null;
        }

        if (payload?.Type is null || payload.Data?.Id is null)
            return Task.FromResult(Result.Success(new VideoWebhookEvent(VideoWebhookAction.None, Guid.Empty, 0, 0)));

        VideoWebhookEvent @event = payload.Type switch
        {
            // Mux does not expose the stored asset size in webhook payloads.
            "video.asset.ready" => new VideoWebhookEvent(
                VideoWebhookAction.Ready,
                MuxVideoService.ToDeterministicGuid(payload.Data.Id),
                (int)Math.Round(payload.Data.Duration ?? 0),
                0),
            "video.asset.errored" => new VideoWebhookEvent(
                VideoWebhookAction.Failed,
                MuxVideoService.ToDeterministicGuid(payload.Data.Id),
                0,
                0),
            _ => new VideoWebhookEvent(VideoWebhookAction.None, Guid.Empty, 0, 0)
        };

        return Task.FromResult(Result.Success(@event));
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
        double? Duration);
}
