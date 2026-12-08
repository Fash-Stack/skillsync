using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Abstractions;

internal sealed record VideoUploadTicket(Guid AssetId, Uri UploadUrl);

internal sealed record VideoPlaybackLink(Uri PlayUrl, TimeSpan Lifetime);

internal interface IVideoService
{
    Task<Result<VideoUploadTicket>> CreateUploadAsync(Guid lessonId, CancellationToken cancellationToken);

    Task<Result<VideoPlaybackLink>> GetPlayLinkAsync(Guid assetId, CancellationToken cancellationToken);

    Task<Result> DeleteVideoAsync(Guid assetId, CancellationToken cancellationToken);
}
