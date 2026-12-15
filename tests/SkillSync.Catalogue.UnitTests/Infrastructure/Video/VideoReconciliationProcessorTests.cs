using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;
using SkillSync.Catalogue.Infrastructure.Video;

using Microsoft.Extensions.Options;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Infrastructure.Video;

public class VideoReconciliationProcessorTests
{
    private readonly ICourseRepository _repository = Substitute.For<ICourseRepository>();
    private readonly StubVideoService _videoService = new();

    public VideoReconciliationProcessorTests()
    {
        _repository
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
    }

    [Fact]
    public async Task ProcessCourses_WhenProviderReportsReady_MarksVideoReadyAndSaves()
    {
        var course = CreateProcessingCourse(out var lesson);
        _videoService.Status = new Func<string, Task<Result<VideoAssetState>>>(
            _ => Task.FromResult(Result.Success(new VideoAssetState(
                VideoAssetStateKind.Ready, 90, null, "mux-playback-1", "mux-asset-1"))));

        var processor = CreateProcessor();

        await processor.ProcessCoursesAsync(new[] { course }, CancellationToken.None);

        Assert.Equal(VideoStatus.Ready, lesson.VideoStatus);
        Assert.Equal(90, lesson.VideoLengthSeconds);
        Assert.Null(lesson.VideoSizeBytes);
        Assert.Equal("mux-playback-1", lesson.VideoPlaybackId);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCourses_WhenProviderStillProcessing_LeavesVideoInProcessing()
    {
        var course = CreateProcessingCourse(out var lesson);
        _videoService.Status = new Func<string, Task<Result<VideoAssetState>>>(
            _ => Task.FromResult(Result.Success(new VideoAssetState(
                VideoAssetStateKind.Processing, null, null, null, "mux-asset-1"))));

        var processor = CreateProcessor();

        await processor.ProcessCoursesAsync(new[] { course }, CancellationToken.None);

        Assert.Equal(VideoStatus.Processing, lesson.VideoStatus);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCourses_WhenProviderReportsFailed_MarksVideoFailedAndSaves()
    {
        var course = CreateProcessingCourse(out var lesson);
        _videoService.Status = new Func<string, Task<Result<VideoAssetState>>>(
            _ => Task.FromResult(Result.Success(new VideoAssetState(
                VideoAssetStateKind.Failed, null, null, null, "mux-asset-1"))));

        var processor = CreateProcessor();

        await processor.ProcessCoursesAsync(new[] { course }, CancellationToken.None);

        Assert.Equal(VideoStatus.Failed, lesson.VideoStatus);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCourses_WhenUploadingLessonHasNoAssetId_UsesUploadIdAndMarksReady()
    {
        var course = CreateUploadingCourse(out var lesson);
        Assert.Null(lesson.VideoAssetId);

        string? lookedUpUploadId = null;
        _videoService.UploadStatus = uploadId =>
        {
            lookedUpUploadId = uploadId;
            return Task.FromResult(Result.Success(new VideoAssetState(
                VideoAssetStateKind.Ready, 90, null, "mux-playback-1", "mux-asset-1")));
        };

        await CreateProcessor().ProcessCoursesAsync(new[] { course }, CancellationToken.None);

        Assert.Equal("mux-upload-1", lookedUpUploadId);
        Assert.Equal(VideoStatus.Ready, lesson.VideoStatus);
        Assert.Equal("mux-asset-1", lesson.VideoAssetId);
        Assert.Equal("mux-playback-1", lesson.VideoPlaybackId);
        Assert.Equal(90, lesson.VideoLengthSeconds);
        Assert.Null(lesson.VideoSizeBytes);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCourses_WhenUploadHasAssetButNotReady_MovesToProcessingWithAssetId()
    {
        var course = CreateUploadingCourse(out var lesson);

        _videoService.UploadStatus = _ => Task.FromResult(Result.Success(new VideoAssetState(
            VideoAssetStateKind.Processing, null, null, null, "mux-asset-1")));

        await CreateProcessor().ProcessCoursesAsync(new[] { course }, CancellationToken.None);

        Assert.Equal(VideoStatus.Processing, lesson.VideoStatus);
        Assert.Equal("mux-asset-1", lesson.VideoAssetId);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCourses_WhenUploadTimedOut_MarksUploadingLessonFailed()
    {
        var course = CreateUploadingCourse(out var lesson);

        _videoService.UploadStatus = _ => Task.FromResult(Result.Success(new VideoAssetState(
            VideoAssetStateKind.Failed, null, null, null, null)));

        await CreateProcessor().ProcessCoursesAsync(new[] { course }, CancellationToken.None);

        Assert.Equal(VideoStatus.Failed, lesson.VideoStatus);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    private static Course CreateUploadingCourse(out Lesson lesson)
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
            "Test Course",
            "A short description",
            1000,
            "USD",
            "Beginner",
            "English").IsSuccess);

        var sectionId = course.AddSection("Section 1").Value;

        Assert.True(course.AddLesson(
            sectionId,
            "Lesson 1",
            LessonTypes.Video,
            "https://example.com/lesson",
            10,
            false).IsSuccess);

        lesson = course.Sections.First().Lessons.First();

        Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-1").IsSuccess);

        return course;
    }

    private static Course CreateProcessingCourse(out Lesson lesson)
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
            "Test Course",
            "A short description",
            1000,
            "USD",
            "Beginner",
            "English").IsSuccess);

        var sectionId = course.AddSection("Section 1").Value;

        Assert.True(course.AddLesson(
            sectionId,
            "Lesson 1",
            LessonTypes.Video,
            "https://example.com/lesson",
            10,
            false).IsSuccess);

        lesson = course.Sections.First().Lessons.First();

        Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-1").IsSuccess);
        Assert.True(course.ApplyVideoAssetCreated(lesson.Id, "mux-asset-1", null).IsSuccess);

        return course;
    }

    private VideoReconciliationProcessor CreateProcessor() =>
        new(
            null!,
            _videoService,
            Options.Create(new VideoOptions()),
            _repository);

    private sealed class StubVideoService : IVideoService
    {
        public Func<string, Task<Result<VideoAssetState>>> Status { get; set; } =
            _ => Task.FromResult(Result.Success(new VideoAssetState(
                VideoAssetStateKind.Ready, null, null, null, null)));

        public Task<Result<VideoUploadTicket>> CreateUploadAsync(Guid lessonId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Result<VideoPlaybackLink>> GetPlayLinkAsync(string playbackId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Func<string, Task<Result<VideoAssetState>>> UploadStatus { get; set; } =
            _ => Task.FromResult(Result.Success(new VideoAssetState(
                VideoAssetStateKind.Unknown, null, null, null, null)));

        public Task<Result<VideoAssetState>> GetAssetStatusAsync(string assetId, CancellationToken cancellationToken) =>
            Status(assetId);

        public Task<Result<VideoAssetState>> GetUploadStatusAsync(string uploadId, CancellationToken cancellationToken) =>
            UploadStatus(uploadId);

        public Task<Result> DeleteVideoAsync(string assetId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Result> CancelUploadAsync(string uploadId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
