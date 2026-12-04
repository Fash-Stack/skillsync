using SkillSync.Catalogue.Domain;
using SkillSync.Catalogue.Domain.Events;

namespace SkillSync.Catalogue.UnitTests.Domain;

public class CourseTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);

    private static Course CreateCourse(Guid? instructorId = null) =>
        Course.Create(
            instructorId ?? Guid.NewGuid(),
            "Test Course",
            1000,
            "usd",
            "Beginner",
            "English",
            Now);

    private static void MakePublishable(Course course)
    {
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
            "Video",
            "https://example.com/lesson",
            10,
            false).IsSuccess);
    }

    [Fact]
    public void Create_WithValidValues_StartsAsDraft()
    {
        var instructorId = Guid.NewGuid();

        var course = CreateCourse(instructorId);

        Assert.Equal(instructorId, course.InstructorId);
        Assert.Equal(CourseStatus.Draft, course.Status);
        Assert.Equal("USD", course.Currency);
        Assert.Null(course.PublishedAtUtc);
    }

    [Fact]
    public void Publish_WithValidContent_PublishesAndRaisesDomainEvent()
    {
        var course = CreateCourse();
        MakePublishable(course);

        var result = course.Publish(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(CourseStatus.Published, course.Status);
        Assert.Equal(Now, course.PublishedAtUtc);

        var domainEvent = Assert.Single(course.DomainEvents);
        var published = Assert.IsType<CoursePublishedDomainEvent>(domainEvent);
        Assert.Equal(course.Id, published.CourseId);
        Assert.Equal(course.InstructorId, published.InstructorId);
    }

    [Fact]
    public void Publish_WithoutDescription_ReturnsMissingDescription()
    {
        var course = CreateCourse();
        var sectionId = course.AddSection("Section 1").Value;
        course.AddLesson(sectionId, "Lesson 1", "Video", "link", 10, false);

        var result = course.Publish(Now);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.MissingDescription, result.Error);
    }

    [Fact]
    public void Publish_WithoutSections_ReturnsNoSections()
    {
        var course = CreateCourse();
        course.UpdateDetails("Test Course", "A short description", 1000, "USD", "Beginner", "English");

        var result = course.Publish(Now);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.NoSections, result.Error);
    }

    [Fact]
    public void Publish_WithSectionWithoutLessons_ReturnsEmptySection()
    {
        var course = CreateCourse();
        course.UpdateDetails("Test Course", "A short description", 1000, "USD", "Beginner", "English");
        course.AddSection("Section 1");

        var result = course.Publish(Now);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.EmptySection, result.Error);
    }

    [Fact]
    public void Publish_WhenAlreadyPublished_ReturnsCourseAlreadyPublished()
    {
        var course = CreateCourse();
        MakePublishable(course);
        course.Publish(Now);

        var result = course.Publish(Now);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseAlreadyPublished, result.Error);
    }

    [Fact]
    public void Unpublish_WhenPublished_UnpublishesAndRaisesDomainEvent()
    {
        var course = CreateCourse();
        MakePublishable(course);
        course.Publish(Now);
        course.ClearDomainEvents();

        var result = course.Unpublish(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(CourseStatus.Unpublished, course.Status);
        Assert.Null(course.PublishedAtUtc);

        var domainEvent = Assert.Single(course.DomainEvents);
        Assert.IsType<CourseUnpublishedDomainEvent>(domainEvent);
    }

    [Fact]
    public void Unpublish_WhenNotPublished_ReturnsCourseNotPublished()
    {
        var course = CreateCourse();

        var result = course.Unpublish(Now);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotPublished, result.Error);
    }

    [Fact]
    public void AddSection_AssignsSequentialPositions()
    {
        var course = CreateCourse();

        course.AddSection("First");
        course.AddSection("Second");
        course.AddSection("Third");

        Assert.Equal(
            ["First", "Second", "Third"],
            course.Sections.Select(section => section.Title));
        Assert.Equal([1, 2, 3], course.Sections.Select(section => section.Position));
    }

    [Fact]
    public void AddSection_AtRequestedPosition_ReordersSections()
    {
        var course = CreateCourse();
        course.AddSection("First");
        course.AddSection("Second");

        course.AddSection("Inserted", position: 2);

        Assert.Equal(
            ["First", "Inserted", "Second"],
            course.Sections.Select(section => section.Title));
        Assert.Equal([1, 2, 3], course.Sections.Select(section => section.Position));
    }

    [Fact]
    public void RemoveSection_RenumbersRemainingSections()
    {
        var course = CreateCourse();
        course.AddSection("First");
        var secondId = course.AddSection("Second").Value;
        course.AddSection("Third");

        var result = course.RemoveSection(secondId);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            ["First", "Third"],
            course.Sections.Select(section => section.Title));
        Assert.Equal([1, 2], course.Sections.Select(section => section.Position));
    }

    [Fact]
    public void MoveSection_ReordersSections()
    {
        var course = CreateCourse();
        course.AddSection("First");
        course.AddSection("Second");
        var thirdId = course.AddSection("Third").Value;

        var result = course.MoveSection(thirdId, 1);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            ["Third", "First", "Second"],
            course.Sections.Select(section => section.Title));
        Assert.Equal([1, 2, 3], course.Sections.Select(section => section.Position));
    }

    [Fact]
    public void AddLesson_AssignsSequentialPositions()
    {
        var course = CreateCourse();
        var sectionId = course.AddSection("Section").Value;

        course.AddLesson(sectionId, "First", "Video", "link-1", 5, false);
        course.AddLesson(sectionId, "Second", "Video", "link-2", 5, false);

        var lessons = course.FindSection(sectionId)!.Lessons;

        Assert.Equal(["First", "Second"], lessons.Select(lesson => lesson.Title));
        Assert.Equal([1, 2], lessons.Select(lesson => lesson.Position));
    }

    [Fact]
    public void RemoveLesson_RenumbersRemainingLessons()
    {
        var course = CreateCourse();
        var sectionId = course.AddSection("Section").Value;
        course.AddLesson(sectionId, "First", "Video", "link-1", 5, false);
        var secondId = course.AddLesson(sectionId, "Second", "Video", "link-2", 5, false).Value;
        course.AddLesson(sectionId, "Third", "Video", "link-3", 5, false);

        var result = course.RemoveLesson(sectionId, secondId);

        var lessons = course.FindSection(sectionId)!.Lessons;

        Assert.True(result.IsSuccess);
        Assert.Equal(["First", "Third"], lessons.Select(lesson => lesson.Title));
        Assert.Equal([1, 2], lessons.Select(lesson => lesson.Position));
    }

    [Fact]
    public void MoveLesson_ReordersLessons()
    {
        var course = CreateCourse();
        var sectionId = course.AddSection("Section").Value;
        course.AddLesson(sectionId, "First", "Video", "link-1", 5, false);
        course.AddLesson(sectionId, "Second", "Video", "link-2", 5, false);
        var thirdId = course.AddLesson(sectionId, "Third", "Video", "link-3", 5, false).Value;

        var result = course.MoveLesson(sectionId, thirdId, 1);

        var lessons = course.FindSection(sectionId)!.Lessons;

        Assert.True(result.IsSuccess);
        Assert.Equal(["Third", "First", "Second"], lessons.Select(lesson => lesson.Title));
        Assert.Equal([1, 2, 3], lessons.Select(lesson => lesson.Position));
    }
}
