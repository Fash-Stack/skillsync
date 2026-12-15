using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.Video;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Application.Video;

public class GetFreePreviewPlayLinkHandlerTests
{
    private readonly ICourseRepository _repository = Substitute.For<ICourseRepository>();
    private readonly IVideoService _videoService = Substitute.For<IVideoService>();

    [Fact]
    public async Task Handle_WhenFreePreviewReady_ReturnsPublicStreamUrlWithPlaybackId()
    {
        var course = PublishedCourse(freePreview: true, withPlaybackId: true, out var lesson, out var playbackId);
        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);
        _videoService
            .GetPlayLinkAsync(playbackId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new VideoPlaybackLink(
                new Uri($"https://stream.mux.com/{playbackId}.m3u8"), TimeSpan.FromHours(1))));

        var result = await CreateHandler().Handle(
            new GetFreePreviewPlayLinkQuery(course.Id, lesson.Id),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal($"https://stream.mux.com/{playbackId}.m3u8", result.Value.PlayUrl);
    }

    [Fact]
    public async Task Handle_WhenNotFreePreview_NeverReturnsPlaybackIdOrPlayUrl()
    {
        var course = PublishedCourse(freePreview: false, withPlaybackId: true, out var lesson, out _);
        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new GetFreePreviewPlayLinkQuery(course.Id, lesson.Id),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.LessonNotFreePreview, result.Error);

        await _videoService.DidNotReceive()
            .GetPlayLinkAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenFreePreviewReadyButNoPlaybackId_ReturnsVideoNotReady()
    {
        var course = PublishedCourse(freePreview: true, withPlaybackId: false, out var lesson, out _);
        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new GetFreePreviewPlayLinkQuery(course.Id, lesson.Id),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.VideoNotReady, result.Error);

        await _videoService.DidNotReceive()
            .GetPlayLinkAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    private GetFreePreviewPlayLinkHandler CreateHandler() => new(_repository, _videoService);

    private static Course PublishedCourse(
        bool freePreview,
        bool withPlaybackId,
        out Lesson lesson,
        out string playbackId)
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
            freePreview).IsSuccess);

        lesson = course.Sections.First().Lessons.First();

        if (withPlaybackId)
        {
            CourseTestData.MakeLessonVideoReady(course, lesson.Id, out _, out playbackId);
        }
        else
        {
            playbackId = string.Empty;
            Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-1").IsSuccess);
            Assert.True(course.MarkVideoReady(lesson.Id, "mux-asset-1", null, 10, null).IsSuccess);
        }

        Assert.True(course.Submit().IsSuccess);
        Assert.True(course.Approve(CourseTestData.Now).IsSuccess);

        return course;
    }
}
