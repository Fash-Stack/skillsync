using SkillSync.Catalogue.Domain;

namespace SkillSync.Catalogue.UnitTests;

internal static class CourseTestData
{
    public static readonly DateTimeOffset Now =
        new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);

    public static Course CreateDraft(Guid instructorId) =>
        Course.Create(
            instructorId,
            "Test Course",
            1000,
            "usd",
            "Beginner",
            "English",
            Now);

    public static Course CreateSubmitable(Guid instructorId)
    {
        var course = CreateDraft(instructorId);

        course.UpdateDetails(
            "Test Course",
            "A short description",
            1000,
            "USD",
            "Beginner",
            "English");

        var sectionId = course.AddSection("Section 1").Value;

        var lessonId = course.AddLesson(
            sectionId,
            "Lesson 1",
            "Video",
            "https://example.com/lesson",
            10,
            false).Value;

        MakeLessonVideoReady(course, lessonId);

        return course;
    }

    public static string MakeLessonVideoReady(Course course, Guid lessonId) =>
        MakeLessonVideoReady(course, lessonId, out _, out _);

    public static string MakeLessonVideoReady(Course course, Guid lessonId, out string assetId, out string playbackId)
    {
        assetId = $"mux-asset-{Guid.NewGuid():D}";
        playbackId = $"mux-playback-{Guid.NewGuid():D}";

        if (!course.AttachVideoAsset(lessonId, $"mux-upload-{Guid.NewGuid():D}").IsSuccess ||
            !course.MarkVideoProcessing(lessonId).IsSuccess ||
            !course.MarkVideoReady(lessonId, assetId, playbackId, 600, 123_456).IsSuccess)
        {
            throw new InvalidOperationException("Expected the lesson video to become ready.");
        }

        return assetId;
    }

    public static Course CreateInReview(Guid instructorId)
    {
        var course = CreateSubmitable(instructorId);

        if (!course.Submit().IsSuccess)
            throw new InvalidOperationException("Expected the course to be submitted.");

        course.ClearDomainEvents();

        return course;
    }

    public static Course CreatePublished(Guid instructorId)
    {
        var course = CreateInReview(instructorId);

        if (!course.Approve(Now).IsSuccess)
            throw new InvalidOperationException("Expected the course to be approved.");

        course.ClearDomainEvents();

        return course;
    }

    public static Course CreateArchived(Guid instructorId)
    {
        var course = CreatePublished(instructorId);

        if (!course.Archive(Now).IsSuccess)
            throw new InvalidOperationException("Expected the course to be archived.");

        course.ClearDomainEvents();

        return course;
    }
}
