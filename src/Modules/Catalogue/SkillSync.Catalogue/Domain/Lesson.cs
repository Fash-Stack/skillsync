using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Domain;

// Allowed video status moves (a lesson never moves backwards):
//   None      -> Uploading  (StartUpload)
//   Failed    -> Uploading  (StartUpload, a new upload attempt)
//   Uploading -> Uploading  (StartUpload, restart after an abandoned upload)
//   Uploading -> Processing (AssignAsset, video.upload.asset_created)
//   Uploading -> Ready      (MarkReady, video.asset.ready arrived first)
//   Uploading -> Failed     (MarkFailed)
//   Processing-> Ready      (MarkReady)
//   Processing-> Failed     (MarkFailed)
// Ready and Failed are terminal for webhook events. Duplicate or late
// events are handled as no-ops by the webhook handler, not here.
internal sealed class Lesson
{
    public Guid Id { get; private set; }
    public string Title { get; private set; } = null!;
    public string Type { get; private set; } = null!;
    public string ContentLink { get; private set; } = null!;
    public int DurationMinutes { get; private set; }
    public bool FreePreview { get; private set; }
    public int Position { get; private set; }
    public string? VideoUploadId { get; private set; }
    public string? VideoAssetId { get; private set; }
    public string? VideoPlaybackId { get; private set; }
    public VideoStatus VideoStatus { get; private set; }
    public int? VideoLengthSeconds { get; private set; }
    public long? VideoSizeBytes { get; private set; }
    public DateTimeOffset? VideoStatusChangedAtUtc { get; private set; }

    private Lesson()
    {
    }

    internal Lesson(
        string title,
        string type,
        string contentLink,
        int durationMinutes,
        bool freePreview,
        int position)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentLink);
        ArgumentOutOfRangeException.ThrowIfNegative(durationMinutes);
        ArgumentOutOfRangeException.ThrowIfNegative(position);

        Id = Guid.NewGuid();
        Title = title.Trim();
        Type = type.Trim();
        ContentLink = contentLink.Trim();
        DurationMinutes = durationMinutes;
        FreePreview = freePreview;
        Position = position;
    }

    internal void SetPosition(int position)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(position);

        Position = position;
    }

    internal Result StartUpload(string uploadId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uploadId);

        if (VideoStatus is not (VideoStatus.None or VideoStatus.Failed or VideoStatus.Uploading))
            return Result.Failure(CatalogueErrors.InvalidVideoStatusMove);

        VideoUploadId = uploadId.Trim();
        VideoAssetId = null;
        VideoPlaybackId = null;
        VideoStatus = VideoStatus.Uploading;
        VideoLengthSeconds = null;
        VideoSizeBytes = null;
        VideoStatusChangedAtUtc = DateTimeOffset.UtcNow;

        return Result.Success();
    }

    internal Result AssignAsset(string assetId, string? playbackId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assetId);

        if (VideoStatus is not (VideoStatus.Uploading or VideoStatus.Processing))
            return Result.Failure(CatalogueErrors.InvalidVideoStatusMove);

        VideoAssetId = assetId.Trim();
        VideoPlaybackId = string.IsNullOrWhiteSpace(playbackId) ? VideoPlaybackId : playbackId.Trim();

        if (VideoStatus == VideoStatus.Uploading)
        {
            VideoStatus = VideoStatus.Processing;
            VideoStatusChangedAtUtc = DateTimeOffset.UtcNow;
        }

        return Result.Success();
    }

    internal Result MarkProcessing()
    {
        if (VideoStatus != VideoStatus.Uploading)
            return Result.Failure(CatalogueErrors.InvalidVideoStatusMove);

        VideoStatus = VideoStatus.Processing;

        VideoStatusChangedAtUtc = DateTimeOffset.UtcNow;

        return Result.Success();
    }

    internal Result MarkReady(string? assetId, string? playbackId, int? lengthSeconds, long? sizeBytes)
    {
        if (VideoStatus is not (VideoStatus.Uploading or VideoStatus.Processing))
            return Result.Failure(CatalogueErrors.InvalidVideoStatusMove);

        if (lengthSeconds is < 0)
            throw new ArgumentOutOfRangeException(nameof(lengthSeconds));

        if (sizeBytes is < 0)
            throw new ArgumentOutOfRangeException(nameof(sizeBytes));

        if (!string.IsNullOrWhiteSpace(assetId))
            VideoAssetId = assetId.Trim();

        if (!string.IsNullOrWhiteSpace(playbackId))
            VideoPlaybackId = playbackId.Trim();

        VideoStatus = VideoStatus.Ready;
        VideoLengthSeconds = lengthSeconds;
        VideoSizeBytes = sizeBytes;
        VideoStatusChangedAtUtc = DateTimeOffset.UtcNow;

        return Result.Success();
    }

    internal Result MarkFailed()
    {
        if (VideoStatus is not (VideoStatus.Uploading or VideoStatus.Processing))
            return Result.Failure(CatalogueErrors.InvalidVideoStatusMove);

        VideoStatus = VideoStatus.Failed;

        VideoStatusChangedAtUtc = DateTimeOffset.UtcNow;

        return Result.Success();
    }
}
