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
    long? SizeBytes);

internal sealed record VideoUploadTicket(Guid AssetId, Uri UploadUrl);

internal sealed record VideoPlaybackLink(Uri PlayUrl, TimeSpan Lifetime);

internal interface IVideoService
{
    Task<Result<VideoUploadTicket>> CreateUploadAsync(Guid lessonId, CancellationToken cancellationToken);

    Task<Result<VideoPlaybackLink>> GetPlayLinkAsync(Guid assetId, CancellationToken cancellationToken);

    Task<Result<VideoAssetState>> GetAssetStatusAsync(Guid assetId, CancellationToken cancellationToken);

    Task<Result> DeleteVideoAsync(Guid assetId, CancellationToken cancellationToken);
}
