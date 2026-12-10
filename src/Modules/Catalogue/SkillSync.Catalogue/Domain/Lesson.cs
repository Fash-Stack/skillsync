using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Domain;

internal sealed class Lesson
{
    public Guid Id { get; private set; }
    public string Title { get; private set; } = null!;
    public string Type { get; private set; } = null!;
    public string ContentLink { get; private set; } = null!;
    public int DurationMinutes { get; private set; }
    public bool FreePreview { get; private set; }
    public int Position { get; private set; }
    public Guid VideoAssetId { get; private set; }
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

    internal Result StartUpload(Guid assetId)
    {
        if (VideoStatus is not (VideoStatus.None or VideoStatus.Failed))
            return Result.Failure(CatalogueErrors.InvalidVideoStatusMove);

        VideoAssetId = assetId;
        VideoStatus = VideoStatus.Uploading;
        VideoLengthSeconds = null;
        VideoSizeBytes = null;
        VideoStatusChangedAtUtc = DateTimeOffset.UtcNow;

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

    internal Result MarkReady(int lengthSeconds, long sizeBytes)
    {
        if (VideoStatus != VideoStatus.Processing)
            return Result.Failure(CatalogueErrors.InvalidVideoStatusMove);

        ArgumentOutOfRangeException.ThrowIfNegative(lengthSeconds);
        ArgumentOutOfRangeException.ThrowIfNegative(sizeBytes);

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
