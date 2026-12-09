using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.Video;
using SkillSync.Catalogue.Domain;
using SkillSync.Catalogue.Infrastructure.Video;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Application.Video;

public class VideoWebhookHandlerTests
{
    private readonly ICourseRepository _repository = Substitute.For<ICourseRepository>();
    private readonly FakeVideoWebhookProcessor _webhookProcessor = new();

    public VideoWebhookHandlerTests()
    {
        _repository
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
    }

    [Fact]
    public async Task Handle_WhenAssetBelongsToNoCourse_SucceedsWithoutSaving()
    {
        _repository
            .GetByVideoAssetIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((Course?)null);

        var result = await CreateHandler().Handle(
            WebhookCommand("ready", Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenReadyEvent_MarksVideoReadyAndSaves()
    {
        var course = DraftWithVideoLesson(out var lesson);

        Assert.True(course.AttachVideoAsset(lesson.Id, lesson.Id).IsSuccess);

        _repository
            .GetByVideoAssetIdAsync(lesson.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            WebhookCommand("ready", lesson.Id, lengthSeconds: 90, sizeBytes: 4096),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Ready, lesson.VideoStatus);
        Assert.Equal(90, lesson.VideoLengthSeconds);
        Assert.Equal(4096, lesson.VideoSizeBytes);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenFailedEvent_MarksVideoFailedAndSaves()
    {
        var course = DraftWithVideoLesson(out var lesson);

        Assert.True(course.AttachVideoAsset(lesson.Id, lesson.Id).IsSuccess);

        _repository
            .GetByVideoAssetIdAsync(lesson.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            WebhookCommand("failed", lesson.Id),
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

        _repository
            .GetByVideoAssetIdAsync(lesson.VideoAssetId, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            WebhookCommand("ready", lesson.VideoAssetId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenFailedEventRedelivered_SkipsStateChangeAndSave()
    {
        var course = DraftWithVideoLesson(out var lesson);

        Assert.True(course.AttachVideoAsset(lesson.Id, lesson.Id).IsSuccess);
        Assert.True(course.MarkVideoProcessing(lesson.Id).IsSuccess);
        Assert.True(course.MarkVideoFailed(lesson.Id).IsSuccess);

        _repository
            .GetByVideoAssetIdAsync(lesson.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            WebhookCommand("failed", lesson.Id),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    private static HandleVideoWebhookCommand WebhookCommand(
        string action,
        Guid assetId,
        int lengthSeconds = 0,
        long sizeBytes = 0) =>
        new(
            "t=0,v1=signature",
            $$"""{"assetId":"{{assetId}}","action":"{{action}}","lengthSeconds":{{lengthSeconds}},"sizeBytes":{{sizeBytes}}}""");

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

    private HandleVideoWebhookHandler CreateHandler() => new(_repository, _webhookProcessor);
}
