using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Abstractions;

internal enum VideoAssetStateKind
{
    Processing = 0,
    Ready = 1,
    Failed = 2,
    Unknown = 3
}

internal sealed record VideoAssetState(
    VideoAssetStateKind Kind,
    int? LengthSeconds,
    long? SizeBytes,
    string? PlaybackId,
    string? AssetId);

internal sealed record VideoUploadTicket(string UploadId, Uri UploadUrl);

internal sealed record VideoPlaybackLink(Uri PlayUrl, TimeSpan Lifetime);

internal interface IVideoService
{
    Task<Result<VideoUploadTicket>> CreateUploadAsync(Guid lessonId, CancellationToken cancellationToken);

    Task<Result<VideoPlaybackLink>> GetPlayLinkAsync(string playbackId, CancellationToken cancellationToken);

    Task<Result<VideoAssetState>> GetAssetStatusAsync(string assetId, CancellationToken cancellationToken);

    Task<Result<VideoAssetState>> GetUploadStatusAsync(string uploadId, CancellationToken cancellationToken);

    Task<Result> DeleteVideoAsync(string assetId, CancellationToken cancellationToken);

    Task<Result> CancelUploadAsync(string uploadId, CancellationToken cancellationToken);
}
