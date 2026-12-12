using SkillSync.Catalogue.Domain;

namespace SkillSync.Catalogue.UnitTests.Domain;

public class LessonVideoTests
{
    private const int LengthSeconds = 600;
    private const long SizeBytes = 123_456;

    private static Lesson CreateVideoLesson() =>
        new("Lesson 1", LessonTypes.Video, "https://example.com/lesson", 10, false, 1);

    private static Lesson Upload()
    {
        var lesson = CreateVideoLesson();
        var result = lesson.StartUpload(Guid.NewGuid());
        Assert.True(result.IsSuccess);
        return lesson;
    }

    private static Lesson Processing()
    {
        var lesson = Upload();
        var result = lesson.MarkProcessing();
        Assert.True(result.IsSuccess);
        return lesson;
    }

    private static Lesson Ready()
    {
        var lesson = Processing();
        var result = lesson.MarkReady(LengthSeconds, SizeBytes);
        Assert.True(result.IsSuccess);
        return lesson;
    }

    // StartUpload (None/Failed -> Uploading)

    [Fact]
    public void StartUpload_WhenNone_StartsUploading()
    {
        var lesson = CreateVideoLesson();
        var assetId = Guid.NewGuid();

        var result = lesson.StartUpload(assetId);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Uploading, lesson.VideoStatus);
        Assert.Equal(assetId, lesson.VideoAssetId);
        Assert.Null(lesson.VideoLengthSeconds);
        Assert.Null(lesson.VideoSizeBytes);
    }

    [Fact]
    public void StartUpload_WhenFailed_RestartsUploadingWithNewAsset()
    {
        var lesson = Upload();
        var oldAssetId = lesson.VideoAssetId;
        Assert.True(lesson.MarkProcessing().IsSuccess);
        Assert.True(lesson.MarkFailed().IsSuccess);

        var newAssetId = Guid.NewGuid();
        var result = lesson.StartUpload(newAssetId);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Uploading, lesson.VideoStatus);
        Assert.Equal(newAssetId, lesson.VideoAssetId);
        Assert.NotEqual(oldAssetId, lesson.VideoAssetId);
        Assert.Null(lesson.VideoLengthSeconds);
        Assert.Null(lesson.VideoSizeBytes);
    }

    [Fact]
    public void StartUpload_WhenUploading_ReturnsInvalidVideoStatusMove()
    {
        var lesson = Upload();
        var result = lesson.StartUpload(Guid.NewGuid());

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.Uploading, lesson.VideoStatus);
    }

    [Fact]
    public void StartUpload_WhenProcessing_ReturnsInvalidVideoStatusMove()
    {
        var lesson = Processing();
        var result = lesson.StartUpload(Guid.NewGuid());

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.Processing, lesson.VideoStatus);
    }

    [Fact]
    public void StartUpload_WhenReady_ReturnsInvalidVideoStatusMoveAndKeepsState()
    {
        var lesson = Ready();
        var result = lesson.StartUpload(Guid.NewGuid());

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.Ready, lesson.VideoStatus);
        Assert.Equal(LengthSeconds, lesson.VideoLengthSeconds);
        Assert.Equal(SizeBytes, lesson.VideoSizeBytes);
    }

    // MarkProcessing (Uploading -> Processing)

    [Fact]
    public void MarkProcessing_WhenUploading_TransitionsToProcessing()
    {
        var lesson = Upload();

        var result = lesson.MarkProcessing();

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Processing, lesson.VideoStatus);
    }

    [Fact]
    public void MarkProcessing_WhenNone_ReturnsInvalidVideoStatusMove()
    {
        var lesson = CreateVideoLesson();

        var result = lesson.MarkProcessing();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.None, lesson.VideoStatus);
    }

    [Fact]
    public void MarkProcessing_WhenProcessing_ReturnsInvalidVideoStatusMove()
    {
        var lesson = Processing();

        var result = lesson.MarkProcessing();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.Processing, lesson.VideoStatus);
    }

    [Fact]
    public void MarkProcessing_WhenReady_ReturnsInvalidVideoStatusMove()
    {
        var lesson = Ready();

        var result = lesson.MarkProcessing();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.Ready, lesson.VideoStatus);
    }

    [Fact]
    public void MarkProcessing_WhenFailed_ReturnsInvalidVideoStatusMove()
    {
        var lesson = Upload();
        Assert.True(lesson.MarkFailed().IsSuccess);

        var result = lesson.MarkProcessing();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.Failed, lesson.VideoStatus);
    }

    // MarkReady (Processing -> Ready)

    [Fact]
    public void MarkReady_WhenProcessing_TransitionsToReadyAndStoresMetadata()
    {
        var lesson = Processing();

        var result = lesson.MarkReady(LengthSeconds, SizeBytes);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Ready, lesson.VideoStatus);
        Assert.Equal(LengthSeconds, lesson.VideoLengthSeconds);
        Assert.Equal(SizeBytes, lesson.VideoSizeBytes);
    }

    [Fact]
    public void MarkReady_WhenNone_ReturnsInvalidVideoStatusMove()
    {
        var lesson = CreateVideoLesson();

        var result = lesson.MarkReady(LengthSeconds, SizeBytes);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.None, lesson.VideoStatus);
    }

    [Fact]
    public void MarkReady_WhenUploading_ReturnsInvalidVideoStatusMove()
    {
        var lesson = Upload();

        var result = lesson.MarkReady(LengthSeconds, SizeBytes);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.Uploading, lesson.VideoStatus);
    }

    [Fact]
    public void MarkReady_WhenReady_ReturnsInvalidVideoStatusMove()
    {
        var lesson = Ready();

        var result = lesson.MarkReady(LengthSeconds, SizeBytes);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.Ready, lesson.VideoStatus);
    }

    [Fact]
    public void MarkReady_WhenFailed_ReturnsInvalidVideoStatusMove()
    {
        var lesson = Upload();
        Assert.True(lesson.MarkFailed().IsSuccess);

        var result = lesson.MarkReady(LengthSeconds, SizeBytes);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.Failed, lesson.VideoStatus);
    }

    [Fact]
    public void MarkReady_WithNegativeLength_Throws()
    {
        var lesson = Processing();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => lesson.MarkReady(-1, SizeBytes));
    }

    [Fact]
    public void MarkReady_WithNegativeSize_Throws()
    {
        var lesson = Processing();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => lesson.MarkReady(LengthSeconds, -1));
    }

    // MarkFailed (Uploading/Processing -> Failed)

    [Fact]
    public void MarkFailed_WhenUploading_TransitionsToFailed()
    {
        var lesson = Upload();

        var result = lesson.MarkFailed();

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Failed, lesson.VideoStatus);
    }

    [Fact]
    public void MarkFailed_WhenProcessing_TransitionsToFailed()
    {
        var lesson = Processing();

        var result = lesson.MarkFailed();

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Failed, lesson.VideoStatus);
    }

    [Fact]
    public void MarkFailed_WhenNone_ReturnsInvalidVideoStatusMove()
    {
        var lesson = CreateVideoLesson();

        var result = lesson.MarkFailed();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.None, lesson.VideoStatus);
    }

    [Fact]
    public void MarkFailed_WhenReady_ReturnsInvalidVideoStatusMove()
    {
        var lesson = Ready();

        var result = lesson.MarkFailed();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.Ready, lesson.VideoStatus);
    }

    [Fact]
    public void MarkFailed_WhenFailed_ReturnsInvalidVideoStatusMove()
    {
        var lesson = Upload();
        Assert.True(lesson.MarkFailed().IsSuccess);

        var result = lesson.MarkFailed();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.Failed, lesson.VideoStatus);
    }
}
