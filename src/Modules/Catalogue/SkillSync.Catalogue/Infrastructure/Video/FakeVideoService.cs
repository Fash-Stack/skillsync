using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Infrastructure.Video;

internal sealed class FakeVideoService : IVideoService
{
    public static readonly TimeSpan PlayLinkLifetime = TimeSpan.FromHours(1);

    public Task<Result<VideoUploadTicket>> CreateUploadAsync(Guid lessonId, CancellationToken cancellationToken)
    {
        if (lessonId == Guid.Empty)
            return Task.FromResult(Result.Failure<VideoUploadTicket>(CatalogueErrors.LessonNotFound));

        var ticket = new VideoUploadTicket(
            lessonId,
            new Uri($"https://video.fake.local/upload/{lessonId}"));

        return Task.FromResult(Result.Success(ticket));
    }

    public Task<Result<VideoPlaybackLink>> GetPlayLinkAsync(Guid assetId, CancellationToken cancellationToken)
    {
        if (assetId == Guid.Empty)
            return Task.FromResult(Result.Failure<VideoPlaybackLink>(CatalogueErrors.VideoNotFound));

        var link = new VideoPlaybackLink(
            new Uri($"https://video.fake.local/play/{assetId}.m3u8"),
            PlayLinkLifetime);

        return Task.FromResult(Result.Success(link));
    }

    public Task<Result<VideoAssetState>> GetAssetStatusAsync(Guid assetId, CancellationToken cancellationToken)
    {
        if (assetId == Guid.Empty)
            return Task.FromResult(Result.Failure<VideoAssetState>(CatalogueErrors.VideoNotFound));

        var state = new VideoAssetState(
            VideoAssetStateKind.Ready,
            LengthSeconds: 0,
            SizeBytes: 0);

        return Task.FromResult(Result.Success(state));
    }

    public Task<Result> DeleteVideoAsync(Guid assetId, CancellationToken cancellationToken)
    {
        if (assetId == Guid.Empty)
            return Task.FromResult(Result.Failure(CatalogueErrors.VideoNotFound));

        return Task.FromResult(Result.Success());
    }
}
