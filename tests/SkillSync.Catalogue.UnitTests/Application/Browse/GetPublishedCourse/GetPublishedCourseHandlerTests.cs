using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.Browse.GetPublishedCourse;
using SkillSync.Catalogue.Domain;

namespace SkillSync.Catalogue.UnitTests.Application.Browse.GetPublishedCourse;

public class GetPublishedCourseHandlerTests
{
    private static readonly System.Text.Json.JsonSerializerOptions WebJsonOptions =
        new(System.Text.Json.JsonSerializerDefaults.Web);

    private readonly ICourseRepository _repository = Substitute.For<ICourseRepository>();

    [Fact]
    public async Task Handle_WhenCourseDoesNotExist_ReturnsCourseNotFound()
    {
        _repository
            .GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((Course?)null);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(Guid.NewGuid(), null, false),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotFound, result.Error);
    }

    [Fact]
    public async Task Handle_WhenPublished_ReturnsDetailForAnonymousViewer()
    {
        var course = PublishedCourse();

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, null, false),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(course.Id, result.Value.Id);
        Assert.Equal("Published", result.Value.Status);
        Assert.Single(result.Value.Sections);
        Assert.Null(result.Value.ReturnedReason);
    }

    [Fact]
    public async Task Handle_WhenDraftAndViewerIsAnonymous_ReturnsCourseNotFound()
    {
        var course = CourseTestData.CreateDraft(Guid.NewGuid());

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, null, false),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotFound, result.Error);
    }

    [Fact]
    public async Task Handle_WhenDraftAndViewerIsOwner_ReturnsDetail()
    {
        var instructorId = Guid.NewGuid();
        var course = CourseTestData.CreateDraft(instructorId);

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, instructorId, false),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Draft", result.Value.Status);
    }

    [Fact]
    public async Task Handle_WhenDraftAndViewerIsAdmin_ReturnsDetail()
    {
        var course = CourseTestData.CreateDraft(Guid.NewGuid());

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, Guid.NewGuid(), true),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Draft", result.Value.Status);
    }

    [Fact]
    public async Task Handle_WhenDraftAndViewerIsOwner_ReturnsReturnedReason()
    {
        var instructorId = Guid.NewGuid();
        var course = ReturnedCourse(instructorId);

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, instructorId, false),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Needs work", result.Value.ReturnedReason);
    }

    [Fact]
    public async Task Handle_WhenViewerIsNotOwner_DoesNotReturnReturnedReason()
    {
        var course = ReturnedCourse(Guid.NewGuid());

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, Guid.NewGuid(), true),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.ReturnedReason);
    }

    [Fact]
    public async Task Handle_WhenDraftAndViewerIsAnotherInstructor_ReturnsCourseNotFound()
    {
        var course = ReturnedCourse(Guid.NewGuid());

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, Guid.NewGuid(), false),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotFound, result.Error);
    }

    [Fact]
    public async Task Handle_WhenDraftVideoReadyAndViewerIsOwner_ReturnsVideoStatusAndDuration()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out var lesson);
        CourseTestData.MakeLessonVideoReady(course, lesson.Id);

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, instructorId, false),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var mapped = result.Value.Sections.Single().Lessons.Single();
        Assert.Equal("Ready", mapped.VideoStatus);
        Assert.Equal(600, mapped.DurationSeconds);
        Assert.Null(mapped.FailureReason);
    }

    [Fact]
    public async Task Handle_WhenDraftVideoNeverUploadedAndViewerIsOwner_ReturnsNoneStatus()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out _);

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, instructorId, false),
            CancellationToken.None);

        var mapped = result.Value.Sections.Single().Lessons.Single();
        Assert.Equal("None", mapped.VideoStatus);
        Assert.Null(mapped.DurationSeconds);
        Assert.Null(mapped.FailureReason);
    }

    [Fact]
    public async Task Handle_WhenDraftVideoFailedAndViewerIsOwner_ReturnsGenericFailureReason()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out var lesson);
        Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-1").IsSuccess);
        Assert.True(course.MarkVideoFailed(lesson.Id).IsSuccess);

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, instructorId, false),
            CancellationToken.None);

        var mapped = result.Value.Sections.Single().Lessons.Single();
        Assert.Equal("Failed", mapped.VideoStatus);
        Assert.Equal("Video processing failed.", mapped.FailureReason);
    }

    [Fact]
    public async Task Handle_WhenDraftVideoReadyAndViewerIsAdmin_ReturnsVideoFields()
    {
        var course = DraftWithVideoLesson(Guid.NewGuid(), out var lesson);
        CourseTestData.MakeLessonVideoReady(course, lesson.Id);

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, Guid.NewGuid(), true),
            CancellationToken.None);

        var mapped = result.Value.Sections.Single().Lessons.Single();
        Assert.Equal("Ready", mapped.VideoStatus);
        Assert.Equal(600, mapped.DurationSeconds);
    }

    [Fact]
    public async Task Handle_WhenPublishedVideoReadyAndViewerIsAnonymous_VideoFieldsAreNull()
    {
        var course = PublishedCourse();

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, null, false),
            CancellationToken.None);

        var mapped = result.Value.Sections.Single().Lessons.Single();
        Assert.Null(mapped.VideoStatus);
        Assert.Null(mapped.DurationSeconds);
        Assert.Null(mapped.FailureReason);
    }

    [Fact]
    public async Task Handle_WhenPublishedAndViewerIsNotOwner_VideoFieldsAreNull()
    {
        var course = PublishedCourse();

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, Guid.NewGuid(), false),
            CancellationToken.None);

        var mapped = result.Value.Sections.Single().Lessons.Single();
        Assert.Null(mapped.VideoStatus);
        Assert.Null(mapped.DurationSeconds);
        Assert.Null(mapped.FailureReason);
    }

    [Fact]
    public async Task Handle_WhenLessonIsNotVideoAndViewerIsOwner_VideoFieldsAreNull()
    {
        var instructorId = Guid.NewGuid();
        var course = CourseTestData.CreateDraft(instructorId);
        var sectionId = course.AddSection("Section 1").Value;
        Assert.True(course.AddLesson(
            sectionId, "Reading", "Reading", "https://example.com/lesson", 10, false).IsSuccess);

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, instructorId, false),
            CancellationToken.None);

        var mapped = result.Value.Sections.Single().Lessons.Single();
        Assert.Null(mapped.VideoStatus);
        Assert.Null(mapped.DurationSeconds);
        Assert.Null(mapped.FailureReason);
    }

    [Fact]
    public async Task Handle_WhenOwnerViewsReadyLesson_ResponseNeverContainsProviderIds()
    {
        var instructorId = Guid.NewGuid();
        var course = DraftWithVideoLesson(instructorId, out var lesson);
        var assetId = CourseTestData.MakeLessonVideoReady(course, lesson.Id, out _, out var playbackId);
        var uploadId = lesson.VideoUploadId;

        _repository.GetAsync(course.Id, Arg.Any<CancellationToken>()).Returns(course);

        var result = await CreateHandler().Handle(
            new GetPublishedCourseQuery(course.Id, instructorId, false),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var json = System.Text.Json.JsonSerializer.Serialize(result.Value, WebJsonOptions);

        Assert.DoesNotContain(assetId, json, StringComparison.Ordinal);
        Assert.DoesNotContain(playbackId, json, StringComparison.Ordinal);
        Assert.DoesNotContain(uploadId!, json, StringComparison.Ordinal);
        Assert.DoesNotContain("videoAssetId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("videoUploadId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("videoPlaybackId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("playback", json, StringComparison.OrdinalIgnoreCase);
    }

    private static Course DraftWithVideoLesson(Guid instructorId, out Lesson lesson)
    {
        var course = CourseTestData.CreateDraft(instructorId);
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

    private GetPublishedCourseHandler CreateHandler() => new(_repository);

    private static Course PublishedCourse() =>
        CourseTestData.CreatePublished(Guid.NewGuid());

    private static Course ReturnedCourse(Guid instructorId)
    {
        var course = CourseTestData.CreateInReview(instructorId);

        Assert.True(course.Return("Needs work").IsSuccess);

        return course;
    }
}
