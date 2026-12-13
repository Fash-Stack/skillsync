using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Abstractions;

internal enum VideoWebhookAction
{
    None = 0,
    Ready = 1,
    Failed = 2,
    AssetCreated = 3
}

internal sealed record VideoWebhookEvent(
    VideoWebhookAction Action,
    Guid? LessonId,
    string? UploadId,
    string? AssetId,
    string? PlaybackId,
    int? LengthSeconds,
    long? SizeBytes);

internal interface IVideoWebhookProcessor
{
    Task<Result<VideoWebhookEvent>> ProcessAsync(
        string signatureHeader,
        string body,
        CancellationToken cancellationToken);
}
