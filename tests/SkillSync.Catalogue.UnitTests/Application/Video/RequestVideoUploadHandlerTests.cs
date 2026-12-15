using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.Video;
using SkillSync.Catalogue.Domain;
using SkillSync.Catalogue.Infrastructure.Video;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Application.Video;

public class RequestVideoUploadHandlerTests
{
    private readonly ICourseRepository _repository = Substitute.For<ICourseRepository>();
    private readonly FakeVideoService _videoService = new();

    public RequestVideoUploadHandlerTests()
    {
        _repository
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
    }

    [Fact]
    public async Task Handle_WhenCourseDoesNotExist_ReturnsCourseNotFound()
    {
        _repository
            .GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((Course?)null);

        var result = await CreateHandler().Handle(
            new RequestVideoUploadCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "video/mp4", 1000),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotFound, result.Error);
    }

    [Fact]
    public async Task Handle_WhenNotOwner_ReturnsNotCourseOwner()
    {
        var course = DraftWithVideoLesson(Guid.NewGuid(), out var lesson);

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new RequestVideoUploadCommand(course.Id, lesson.Id, Guid.NewGuid(), "video/mp4", 1000),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.NotCourseOwner, result.Error);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenCourseIsNotDraft_ReturnsCourseNotEditable()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out var lesson);

        Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-1").IsSuccess);
        Assert.True(course.MarkVideoProcessing(lesson.Id).IsSuccess);
        Assert.True(course.MarkVideoReady(lesson.Id, "mux-asset-1", "mux-playback-1", 600, 1).IsSuccess);
        Assert.True(course.Submit().IsSuccess);

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new RequestVideoUploadCommand(course.Id, lesson.Id, instructorId, "video/mp4", 1000),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotEditable, result.Error);
    }

    [Fact]
    public async Task Handle_WhenLessonDoesNotExist_ReturnsLessonNotFound()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out _);

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new RequestVideoUploadCommand(course.Id, Guid.NewGuid(), instructorId, "video/mp4", 1000),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.LessonNotFound, result.Error);
    }

    [Fact]
    public async Task Handle_WhenLessonIsNotVideo_ReturnsLessonNotVideo()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out _);
        var sectionId = course.Sections.First().Id;

        var readingLessonId = course.AddLesson(sectionId, "Reading", "Reading", "link", 5, false).Value;

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new RequestVideoUploadCommand(course.Id, readingLessonId, instructorId, "video/mp4", 1000),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.LessonNotVideo, result.Error);
    }

    [Fact]
    public async Task Handle_WhenVideoLesson_ReturnsTicketAndStartsUpload()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out var lesson);

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new RequestVideoUploadCommand(course.Id, lesson.Id, instructorId, "video/mp4", 1000),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(FakeVideoService.UploadIdFor(lesson.Id), result.Value.UploadId);
        Assert.Contains(lesson.Id.ToString(), result.Value.UploadUrl);
        Assert.Equal(VideoStatus.Uploading, lesson.VideoStatus);
        Assert.Equal(FakeVideoService.UploadIdFor(lesson.Id), lesson.VideoUploadId);
        Assert.Null(lesson.VideoAssetId);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenFileTypeNotAllowed_ReturnsInvalidVideoFileType()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out var lesson);

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new RequestVideoUploadCommand(
                course.Id, lesson.Id, instructorId, "application/zip", 1000),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoFileType, result.Error);
    }

    [Fact]
    public async Task Handle_WhenFileSizeExceedsMax_ReturnsVideoFileTooLarge()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out var lesson);

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new RequestVideoUploadCommand(
                course.Id, lesson.Id, instructorId, "video/mp4", VideoOptions.DefaultMaxUploadSizeBytes + 1),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.VideoFileTooLarge, result.Error);
    }

    [Fact]
    public async Task Handle_WhenVideoPreviouslyFailed_OwnerCanRequestNewUploadLink()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out var lesson);

        Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-old").IsSuccess);
        Assert.True(course.MarkVideoFailed(lesson.Id).IsSuccess);
        Assert.Equal(VideoStatus.Failed, lesson.VideoStatus);

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new RequestVideoUploadCommand(course.Id, lesson.Id, instructorId, "video/mp4", 1000),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Uploading, lesson.VideoStatus);
        Assert.Equal(FakeVideoService.UploadIdFor(lesson.Id), lesson.VideoUploadId);
        Assert.Null(lesson.VideoAssetId);
    }

    [Fact]
    public async Task Handle_WhenUploading_ReturnsNewLinkSavesNewIdAndCancelsOldUpload()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out var lesson);

        Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-old").IsSuccess);
        _videoService.NextUploadId = "mux-upload-new";

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new RequestVideoUploadCommand(course.Id, lesson.Id, instructorId, "video/mp4", 1000),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("mux-upload-new", result.Value.UploadId);
        Assert.Equal(VideoStatus.Uploading, lesson.VideoStatus);
        Assert.Equal("mux-upload-new", lesson.VideoUploadId);
        Assert.Equal("mux-upload-old", Assert.Single(_videoService.CancelledUploadIds));

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenCancelReturns403_NewUploadStillSucceeds()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out var lesson);

        Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-old").IsSuccess);
        _videoService.NextUploadId = "mux-upload-new";
        _videoService.CancelFailure = DomainError.Problem(
            "Catalogue.VideoProviderError",
            "The video provider returned status 403.");

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new RequestVideoUploadCommand(course.Id, lesson.Id, instructorId, "video/mp4", 1000),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("mux-upload-new", lesson.VideoUploadId);
        Assert.Equal("mux-upload-old", Assert.Single(_videoService.CancelledUploadIds));

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenSaveFails_DoesNotCancelOldUpload()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out var lesson);

        Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-old").IsSuccess);
        _videoService.NextUploadId = "mux-upload-new";

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);
        _repository
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(CatalogueErrors.TemporaryWebhookFailure));

        var result = await CreateHandler().Handle(
            new RequestVideoUploadCommand(course.Id, lesson.Id, instructorId, "video/mp4", 1000),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Empty(_videoService.CancelledUploadIds);
    }

    [Fact]
    public async Task Handle_WhenProcessing_ReturnsInvalidVideoStatusMove()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out var lesson);

        Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-1").IsSuccess);
        Assert.True(course.ApplyVideoAssetCreated(lesson.Id, "mux-asset-1", "mux-playback-1").IsSuccess);

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new RequestVideoUploadCommand(course.Id, lesson.Id, instructorId, "video/mp4", 1000),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.Processing, lesson.VideoStatus);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenReady_ReturnsInvalidVideoStatusMove()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out var lesson);

        Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-1").IsSuccess);
        Assert.True(course.ApplyVideoAssetCreated(lesson.Id, "mux-asset-1", "mux-playback-1").IsSuccess);
        Assert.True(course.MarkVideoReady(lesson.Id, "mux-asset-1", "mux-playback-1", 600, 1).IsSuccess);

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new RequestVideoUploadCommand(course.Id, lesson.Id, instructorId, "video/mp4", 1000),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.InvalidVideoStatusMove, result.Error);
        Assert.Equal(VideoStatus.Ready, lesson.VideoStatus);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    private static Course DraftWithVideoLesson(Guid instructorId, out Lesson lesson)
    {
        var course = Course.Create(
            instructorId,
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

    private RequestVideoUploadHandler CreateHandler() =>
        new(
            _repository,
            _videoService,
            Options.Create(new VideoOptions()),
            NullLogger<RequestVideoUploadHandler>.Instance);
}
