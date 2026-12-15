using SkillSync.Catalogue.Domain;

namespace SkillSync.Catalogue.UnitTests.Domain;

public class CourseVideoTests
{
    private static Course CreateCourse(Guid? instructorId = null) =>
        Course.Create(
            instructorId ?? Guid.NewGuid(),
            "Test Course",
            1000,
            "usd",
            "Beginner",
            "English",
            CourseTestData.Now);

    private static Course Draft()
    {
        var course = CreateCourse();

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

        return course;
    }

    private static Course DraftWithNonVideoLesson()
    {
        var course = CreateCourse();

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
            "Reading",
            "https://example.com/lesson",
            10,
            false).IsSuccess);

        return course;
    }

    // AttachVideoAsset

    [Fact]
    public void AttachVideoAsset_WhenDraft_StartsUploading()
    {
        var course = Draft();
        var section = course.Sections.First();
        var lessonId = section.Lessons.First().Id;
        var uploadId = "mux-upload-1";

        var result = course.AttachVideoAsset(lessonId, uploadId);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Uploading, section.Lessons.First().VideoStatus);
        Assert.Equal(uploadId, section.Lessons.First().VideoUploadId);
    }

    [Fact]
    public void AttachVideoAsset_WhenUploading_ReplacesUploadId()
    {
        var course = Draft();
        var lessonId = course.Sections.First().Lessons.First().Id;

        Assert.True(course.AttachVideoAsset(lessonId, "mux-upload-1").IsSuccess);

        var result = course.AttachVideoAsset(lessonId, "mux-upload-2");

        Assert.True(result.IsSuccess);

        var lesson = course.Sections.First().Lessons.First();
        Assert.Equal(VideoStatus.Uploading, lesson.VideoStatus);
        Assert.Equal("mux-upload-2", lesson.VideoUploadId);
    }

    [Fact]
    public void AttachVideoAsset_WhenLessonMissing_ReturnsLessonNotFound()
    {
        var result = Draft().AttachVideoAsset(Guid.NewGuid(), "mux-upload-1");

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.LessonNotFound, result.Error);
    }

    [Fact]
    public void AttachVideoAsset_WhenLessonNotVideo_ReturnsLessonNotVideo()
    {
        var course = DraftWithNonVideoLesson();
        var lessonId = course.Sections.First().Lessons.First().Id;

        var result = course.AttachVideoAsset(lessonId, "mux-upload-1");

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.LessonNotVideo, result.Error);
    }

    [Fact]
    public void AttachVideoAsset_WhenNotDraft_ReturnsCourseNotEditable()
    {
        var course = Draft();
        var lesson = course.Sections.First().Lessons.First();
        Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-1").IsSuccess);
        Assert.True(course.MarkVideoProcessing(lesson.Id).IsSuccess);
        Assert.True(course.MarkVideoReady(lesson.Id, "mux-asset-1", "mux-playback-1", 600, 1).IsSuccess);
        Assert.True(course.Submit().IsSuccess);

        var result = course.AttachVideoAsset(lesson.Id, "mux-upload-1");

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotEditable, result.Error);
    }

    // MarkVideo* by lesson id

    [Fact]
    public void MarkVideoProcessing_WhenUnknownLesson_ReturnsLessonNotFound()
    {
        var result = Draft().MarkVideoProcessing(Guid.NewGuid());

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.LessonNotFound, result.Error);
    }

    [Fact]
    public void MarkVideoReady_WhenProcessing_TransitionsToReady()
    {
        var course = Draft();
        var lessonId = course.Sections.First().Lessons.First().Id;
        var assetId = CourseTestData.MakeLessonVideoReady(course, lessonId);

        var lesson = course.Sections.First().Lessons.First();

        Assert.Equal(assetId, lesson.VideoAssetId);
        Assert.Equal(VideoStatus.Ready, lesson.VideoStatus);
        Assert.Equal(600, lesson.VideoLengthSeconds);
        Assert.Equal(123_456, lesson.VideoSizeBytes);
    }

    [Fact]
    public void MarkVideoFailed_WhenProcessing_TransitionsToFailed()
    {
        var course = Draft();
        var lessonId = course.Sections.First().Lessons.First().Id;
        var uploadId = "mux-upload-1";

        Assert.True(course.AttachVideoAsset(lessonId, uploadId).IsSuccess);
        Assert.True(course.MarkVideoProcessing(lessonId).IsSuccess);

        var result = course.MarkVideoFailed(lessonId);

        Assert.True(result.IsSuccess);
        Assert.Equal(VideoStatus.Failed, course.Sections.First().Lessons.First().VideoStatus);
    }

    // Submit rules

    [Fact]
    public void Submit_WhenVideoLessonNeverUploaded_ReturnsVideoNotReady()
    {
        var course = Draft();

        var result = course.Submit();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.VideoNotReady, result.Error);
        Assert.Equal(CourseStatus.Draft, course.Status);
    }

    [Fact]
    public void Submit_WhenVideoLessonUploading_ReturnsVideoNotReady()
    {
        var course = Draft();
        var lessonId = course.Sections.First().Lessons.First().Id;
        Assert.True(course.AttachVideoAsset(lessonId, "mux-upload-1").IsSuccess);

        var result = course.Submit();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.VideoNotReady, result.Error);
    }

    [Fact]
    public void Submit_WhenVideoLessonProcessing_ReturnsVideoNotReady()
    {
        var course = Draft();
        var lessonId = course.Sections.First().Lessons.First().Id;
        var uploadId = "mux-upload-1";
        Assert.True(course.AttachVideoAsset(lessonId, uploadId).IsSuccess);
        Assert.True(course.MarkVideoProcessing(lessonId).IsSuccess);

        var result = course.Submit();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.VideoNotReady, result.Error);
    }

    [Fact]
    public void Submit_WhenVideoLessonFailed_ReturnsVideoNotReady()
    {
        var course = Draft();
        var lessonId = course.Sections.First().Lessons.First().Id;
        var uploadId = "mux-upload-1";
        Assert.True(course.AttachVideoAsset(lessonId, uploadId).IsSuccess);
        Assert.True(course.MarkVideoProcessing(lessonId).IsSuccess);
        Assert.True(course.MarkVideoFailed(lessonId).IsSuccess);

        var result = course.Submit();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.VideoNotReady, result.Error);
    }

    [Fact]
    public void Submit_WhenAllVideoLessonsReady_Succeeds()
    {
        var course = Draft();
        var lessonId = course.Sections.First().Lessons.First().Id;
        CourseTestData.MakeLessonVideoReady(course, lessonId);

        var result = course.Submit();

        Assert.True(result.IsSuccess);
        Assert.Equal(CourseStatus.InReview, course.Status);
    }

    [Fact]
    public void Submit_WhenNonVideoLessonsOnly_Succeeds()
    {
        var course = DraftWithNonVideoLesson();

        var result = course.Submit();

        Assert.True(result.IsSuccess);
        Assert.Equal(CourseStatus.InReview, course.Status);
    }
}
