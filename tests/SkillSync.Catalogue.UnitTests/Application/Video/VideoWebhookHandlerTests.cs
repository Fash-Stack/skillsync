using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.Video;
using SkillSync.Catalogue.Domain;
using SkillSync.Catalogue.Infrastructure.Video;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Application.Video;

public class VideoWebhookHandlerTests
{
    private const string AssetId = "mux-asset-1";
    private const string PlaybackId = "mux-playback-1";
    private const string UploadId = "mux-upload-1";

    private readonly ICourseRepository _repository = Substitute.For<ICourseRepository>();
    private readonly FakeVideoWebhookProcessor _webhookProcessor = new();

    public VideoWebhookHandlerTests()
    {
        _repository
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
    }

    [Fact]
    public async Task Handle_WhenLessonBelongsToNoCourse_SucceedsWithoutSaving()
    {
        _repository
            .GetByVideoLessonAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((Course?)null);
        _repository
            .GetByVideoAssetIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((Course?)null);
        _repository
            .GetByVideoUploadIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((Course?)null);

        var result = await CreateHandler().Handle(
            WebhookCommand("ready", Guid.NewGuid(), AssetId, PlaybackId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenAssetCreatedEvent_MovesToProcessingAndStoresIds()
    {
        var course = DraftWithUploadingLesson(out var lesson);
        SetupLookup(course, lesson);

        var result = await CreateHandler().Handle(
            WebhookCommand("asset_created", lesson.Id, AssetId, PlaybackId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Processing, lesson.VideoStatus);
        Assert.Equal(AssetId, lesson.VideoAssetId);
        Assert.Equal(PlaybackId, lesson.VideoPlaybackId);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenReadyEvent_MarksVideoReadyAndSaves()
    {
        var course = DraftWithUploadingLesson(out var lesson);
        SetupLookup(course, lesson);

        var result = await CreateHandler().Handle(
            WebhookCommand("ready", lesson.Id, AssetId, PlaybackId, lengthSeconds: 90),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Ready, lesson.VideoStatus);
        Assert.Equal(90, lesson.VideoLengthSeconds);
        Assert.Equal(AssetId, lesson.VideoAssetId);
        Assert.Equal(PlaybackId, lesson.VideoPlaybackId);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenReadyArrivesBeforeAssetCreated_SavesAssetAndPlaybackIds()
    {
        var course = DraftWithUploadingLesson(out var lesson);
        SetupLookup(course, lesson);

        var result = await CreateHandler().Handle(
            WebhookCommand("ready", lesson.Id, AssetId, PlaybackId, lengthSeconds: 12),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Ready, lesson.VideoStatus);
        Assert.Equal(AssetId, lesson.VideoAssetId);
        Assert.Equal(PlaybackId, lesson.VideoPlaybackId);

        // A late asset_created must not move Ready backwards.
        var late = await CreateHandler().Handle(
            WebhookCommand("asset_created", lesson.Id, AssetId, PlaybackId),
            CancellationToken.None);

        Assert.True(late.IsSuccess);
        Assert.Equal(VideoStatus.Ready, lesson.VideoStatus);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenFailedEvent_MarksVideoFailedAndSaves()
    {
        var course = DraftWithUploadingLesson(out var lesson);
        SetupLookup(course, lesson);

        var result = await CreateHandler().Handle(
            WebhookCommand("failed", lesson.Id, AssetId, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Failed, lesson.VideoStatus);
    }

    [Fact]
    public async Task Handle_WhenReadyEventRedelivered_SkipsStateChangeAndSave()
    {
        var course = DraftWithVideoLesson(out var lesson);
        CourseTestData.MakeLessonVideoReady(course, lesson.Id);
        Assert.True(course.Submit().IsSuccess);
        SetupLookup(course, lesson);

        var result = await CreateHandler().Handle(
            WebhookCommand("ready", lesson.Id, lesson.VideoAssetId, lesson.VideoPlaybackId, uploadId: lesson.VideoUploadId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenFailedEventRedelivered_SkipsStateChangeAndSave()
    {
        var course = DraftWithUploadingLesson(out var lesson);
        Assert.True(course.ApplyVideoAssetCreated(lesson.Id, AssetId, PlaybackId).IsSuccess);
        Assert.True(course.MarkVideoFailed(lesson.Id).IsSuccess);
        SetupLookup(course, lesson);

        var result = await CreateHandler().Handle(
            WebhookCommand("failed", lesson.Id, AssetId, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenErroredArrivesAfterReady_DoesNotMoveBackwards()
    {
        var course = DraftWithVideoLesson(out var lesson);
        CourseTestData.MakeLessonVideoReady(course, lesson.Id);
        SetupLookup(course, lesson);

        var result = await CreateHandler().Handle(
            WebhookCommand("failed", lesson.Id, lesson.VideoAssetId, null, uploadId: lesson.VideoUploadId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Ready, lesson.VideoStatus);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenReadyArrivesAfterFailed_DoesNotMoveBackwards()
    {
        var course = DraftWithUploadingLesson(out var lesson);
        Assert.True(course.MarkVideoFailed(lesson.Id).IsSuccess);
        SetupLookup(course, lesson);

        var result = await CreateHandler().Handle(
            WebhookCommand("ready", lesson.Id, AssetId, PlaybackId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Failed, lesson.VideoStatus);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenStoreTemporarilyUnavailable_ReturnsTemporaryFailure()
    {
        _repository
            .GetByVideoLessonAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns<Course?>(_ => throw new TemporaryVideoStoreException(new InvalidOperationException("db down")));

        var result = await CreateHandler().Handle(
            WebhookCommand("ready", Guid.NewGuid(), AssetId, PlaybackId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.TemporaryWebhookFailure, result.Error);
    }

    [Fact]
    public async Task Handle_WhenEventBelongsToOlderUpload_IsIgnored()
    {
        var course = DraftWithUploadingLesson(out var lesson);
        Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-2").IsSuccess);
        SetupLookup(course, lesson);

        var result = await CreateHandler().Handle(
            WebhookCommand("asset_created", lesson.Id, AssetId, PlaybackId, uploadId: "mux-upload-1"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Uploading, lesson.VideoStatus);
        Assert.Null(lesson.VideoAssetId);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenEventBelongsToCurrentUpload_IsApplied()
    {
        var course = DraftWithUploadingLesson(out var lesson);
        Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-2").IsSuccess);
        SetupLookup(course, lesson);

        var result = await CreateHandler().Handle(
            WebhookCommand("asset_created", lesson.Id, AssetId, PlaybackId, uploadId: "mux-upload-2"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Processing, lesson.VideoStatus);
        Assert.Equal(AssetId, lesson.VideoAssetId);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenAssetEventWithoutUploadIdHasDifferentAssetId_IsIgnored()
    {
        var course = DraftWithUploadingLesson(out var lesson);
        Assert.True(course.ApplyVideoAssetCreated(lesson.Id, "mux-asset-current", PlaybackId).IsSuccess);
        SetupLookup(course, lesson);

        var result = await CreateHandler().Handle(
            WebhookCommand("ready", lesson.Id, "mux-asset-old", "mux-playback-old", uploadId: null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Processing, lesson.VideoStatus);
        Assert.Equal("mux-asset-current", lesson.VideoAssetId);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    private void SetupLookup(Course course, Lesson lesson)
    {
        _repository
            .GetByVideoLessonAsync(lesson.Id, Arg.Any<CancellationToken>())
            .Returns(course);
        _repository
            .GetByVideoAssetIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(course);
        _repository
            .GetByVideoUploadIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(course);
    }

    private static HandleVideoWebhookCommand WebhookCommand(
        string action,
        Guid lessonId,
        string? assetId,
        string? playbackId,
        int lengthSeconds = 0,
        long? sizeBytes = null,
        string? uploadId = UploadId)
    {
        var sizePart = sizeBytes is null ? string.Empty : $",\"sizeBytes\":{sizeBytes}";
        var playbackPart = playbackId is null ? string.Empty : $",\"playbackId\":\"{playbackId}\"";
        var assetPart = assetId is null ? string.Empty : $",\"assetId\":\"{assetId}\"";
        var uploadPart = uploadId is null ? string.Empty : $",\"uploadId\":\"{uploadId}\"";

        return new HandleVideoWebhookCommand(
            "t=0,v1=signature",
            $$"""{"action":"{{action}}","lessonId":"{{lessonId}}"{{uploadPart}}{{assetPart}}{{playbackPart}},"lengthSeconds":{{lengthSeconds}}{{sizePart}}}""");
    }

    private static Course DraftWithUploadingLesson(out Lesson lesson)
    {
        var course = DraftWithVideoLesson(out lesson);
        Assert.True(course.AttachVideoAsset(lesson.Id, UploadId).IsSuccess);
        return course;
    }

    private static Course DraftWithVideoLesson(out Lesson lesson)
    {
        var course = Course.Create(
            Guid.NewGuid(),
            "Test Course",
            1000,
            "usd",
            "Beginner",
            "English",
            CourseTestData.Now);

        Assert.True(course.UpdateDetails(
            "Test Course", "A short description", 1000, "USD", "Beginner", "English").IsSuccess);

        var sectionId = course.AddSection("Section 1").Value;

        Assert.True(course.AddLesson(
            sectionId,
            "Lesson 1",
            LessonTypes.Video,
            "https://example.com/lesson",
            10,
            false).IsSuccess);

        lesson = course.Sections.First().Lessons.First();

        return course;
    }

    private HandleVideoWebhookHandler CreateHandler() =>
        new(_repository, _webhookProcessor, NullLogger<HandleVideoWebhookHandler>.Instance);
}
