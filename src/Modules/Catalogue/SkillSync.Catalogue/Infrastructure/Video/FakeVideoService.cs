using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Infrastructure.Video;

internal sealed class FakeVideoService : IVideoService
{
    public static readonly TimeSpan PlayLinkLifetime = TimeSpan.FromHours(1);

    public static string UploadIdFor(Guid lessonId) => $"fake-upload-{lessonId:D}";

    public static string AssetIdFor(Guid lessonId) => $"fake-asset-{lessonId:D}";

    public static string PlaybackIdFor(Guid lessonId) => $"fake-playback-{lessonId:D}";

    public Task<Result<VideoUploadTicket>> CreateUploadAsync(Guid lessonId, CancellationToken cancellationToken)
    {
        if (lessonId == Guid.Empty)
            return Task.FromResult(Result.Failure<VideoUploadTicket>(CatalogueErrors.LessonNotFound));

        var ticket = new VideoUploadTicket(
            UploadIdFor(lessonId),
            new Uri($"https://video.fake.local/upload/{lessonId:D}"));

        return Task.FromResult(Result.Success(ticket));
    }

    public Task<Result<VideoPlaybackLink>> GetPlayLinkAsync(string playbackId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(playbackId))
            return Task.FromResult(Result.Failure<VideoPlaybackLink>(CatalogueErrors.VideoNotFound));

        var link = new VideoPlaybackLink(
            new Uri($"https://video.fake.local/play/{playbackId.Trim()}.m3u8"),
            PlayLinkLifetime);

        return Task.FromResult(Result.Success(link));
    }

    public Task<Result<VideoAssetState>> GetAssetStatusAsync(string assetId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(assetId))
            return Task.FromResult(Result.Failure<VideoAssetState>(CatalogueErrors.VideoNotFound));

        var state = new VideoAssetState(
            VideoAssetStateKind.Ready,
            LengthSeconds: null,
            SizeBytes: null,
            PlaybackId: $"fake-playback-{assetId.Trim()}",
            AssetId: assetId.Trim());

        return Task.FromResult(Result.Success(state));
    }

    public Task<Result<VideoAssetState>> GetUploadStatusAsync(string uploadId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(uploadId))
            return Task.FromResult(Result.Failure<VideoAssetState>(CatalogueErrors.VideoNotFound));

        var suffix = uploadId.Trim().Replace("fake-upload-", string.Empty, StringComparison.Ordinal);
        var assetId = $"fake-asset-{suffix}";

        var state = new VideoAssetState(
            VideoAssetStateKind.Ready,
            LengthSeconds: null,
            SizeBytes: null,
            PlaybackId: $"fake-playback-{suffix}",
            AssetId: assetId);

        return Task.FromResult(Result.Success(state));
    }

    public Task<Result> DeleteVideoAsync(string assetId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(assetId))
            return Task.FromResult(Result.Failure(CatalogueErrors.VideoNotFound));

        return Task.FromResult(Result.Success());
    }
}
