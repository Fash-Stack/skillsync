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

    public static Course CreatePublishable(Guid instructorId)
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

        course.AddLesson(
            sectionId,
            "Lesson 1",
            "Video",
            "https://example.com/lesson",
            10,
            false);

        return course;
    }
}
