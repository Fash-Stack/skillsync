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
            "Video",
            "https://example.com/lesson",
            10,
            false).IsSuccess);

        var lesson = course.FindSection(sectionId)!.Lessons.First();

        Assert.True(course.AttachVideoAsset(lesson.Id, "mux-upload-1").IsSuccess);
        Assert.True(course.MarkVideoProcessing(lesson.Id).IsSuccess);
        Assert.True(course.MarkVideoReady(lesson.Id, "mux-asset-1", "mux-playback-1", 600, 123_456).IsSuccess);

        return course;
    }

    private static Course InReview()
    {
        var course = Draft();

        Assert.True(course.Submit().IsSuccess);
        course.ClearDomainEvents();

        return course;
    }

    private static Course Published()
    {
        var course = InReview();

        Assert.True(course.Approve(Now).IsSuccess);
        course.ClearDomainEvents();

        return course;
    }

    private static Course Archived()
    {
        var course = Published();

        Assert.True(course.Archive(Now).IsSuccess);
        course.ClearDomainEvents();

        return course;
    }

    // Allowed moves

    [Fact]
    public void Submit_WhenDraft_TransitionsToInReview()
    {
        var course = Draft();

        var result = course.Submit();

        Assert.True(result.IsSuccess);
        Assert.Equal(CourseStatus.InReview, course.Status);
        Assert.Null(course.ReturnedReason);
    }

    [Fact]
    public void Submit_ClearsPreviousReturnReason()
    {
        var course = InReview();

        Assert.True(course.Return("Needs work").IsSuccess);
        Assert.Equal("Needs work", course.ReturnedReason);

        Assert.True(course.Submit().IsSuccess);

        Assert.Equal(CourseStatus.InReview, course.Status);
        Assert.Null(course.ReturnedReason);
    }

    [Fact]
    public void Approve_WhenInReview_PublishesAndRaisesDomainEvent()
    {
        var course = InReview();

        var result = course.Approve(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(CourseStatus.Published, course.Status);
        Assert.Equal(Now, course.PublishedAtUtc);
        Assert.True(course.HasEverBeenPublished);

        var domainEvent = Assert.Single(course.DomainEvents);
        var published = Assert.IsType<CoursePublishedDomainEvent>(domainEvent);
        Assert.Equal(course.Id, published.CourseId);
        Assert.Equal(course.InstructorId, published.InstructorId);
    }

    [Fact]
    public void Return_WhenInReview_ReturnsToDraftAndStoresReason()
    {
        var course = InReview();

        var result = course.Return("Needs work");

        Assert.True(result.IsSuccess);
        Assert.Equal(CourseStatus.Draft, course.Status);
        Assert.Equal("Needs work", course.ReturnedReason);
    }

    [Fact]
    public void Archive_WhenPublished_ArchivesAndRaisesDomainEvent()
    {
        var course = Published();

        var result = course.Archive(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(CourseStatus.Archived, course.Status);
        Assert.True(course.HasEverBeenPublished);

        var domainEvent = Assert.Single(course.DomainEvents);
        var archived = Assert.IsType<CourseArchivedDomainEvent>(domainEvent);
        Assert.Equal(course.Id, archived.CourseId);
        Assert.Equal(course.InstructorId, archived.InstructorId);
    }

    [Fact]
    public void Restore_WhenArchived_ReturnsToDraft()
    {
        var course = Archived();

        var result = course.Restore();

        Assert.True(result.IsSuccess);
        Assert.Equal(CourseStatus.Draft, course.Status);
        Assert.Null(course.ReturnedReason);
        Assert.True(course.HasEverBeenPublished);
    }

    // Submit rules

    [Fact]
    public void Submit_WithoutDescription_ReturnsMissingDescription()
    {
        var course = Draft();
        Assert.True(course.UpdateDetails(
            "Test Course", null, 1000, "USD", "Beginner", "English").IsSuccess);

        var result = course.Submit();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.MissingDescription, result.Error);
        Assert.Equal(CourseStatus.Draft, course.Status);
    }

    [Fact]
    public void Submit_WithoutSections_ReturnsNoSections()
    {
        var course = CreateCourse();
        Assert.True(course.UpdateDetails(
            "Test Course", "A short description", 1000, "USD", "Beginner", "English").IsSuccess);

        var result = course.Submit();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.NoSections, result.Error);
    }

    [Fact]
    public void Submit_WithSectionWithoutLessons_ReturnsEmptySection()
    {
        var course = CreateCourse();
        Assert.True(course.UpdateDetails(
            "Test Course", "A short description", 1000, "USD", "Beginner", "English").IsSuccess);
        course.AddSection("Section 1");

        var result = course.Submit();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.EmptySection, result.Error);
    }

    // Refused moves

    [Fact]
    public void Submit_WhenInReview_ReturnsCourseNotDraft()
    {
        var result = InReview().Submit();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotDraft, result.Error);
    }

    [Fact]
    public void Submit_WhenPublished_ReturnsCourseNotDraft()
    {
        var result = Published().Submit();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotDraft, result.Error);
    }

    [Fact]
    public void Submit_WhenArchived_ReturnsCourseNotDraft()
    {
        var result = Archived().Submit();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotDraft, result.Error);
    }

    [Fact]
    public void Approve_WhenDraft_ReturnsCourseNotInReview()
    {
        var result = Draft().Approve(Now);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotInReview, result.Error);
    }

    [Fact]
    public void Approve_WhenPublished_ReturnsCourseNotInReview()
    {
        var result = Published().Approve(Now);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotInReview, result.Error);
    }

    [Fact]
    public void Approve_WhenArchived_ReturnsCourseNotInReview()
    {
        var result = Archived().Approve(Now);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotInReview, result.Error);
    }

    [Fact]
    public void Return_WhenDraft_ReturnsCourseNotInReview()
    {
        var result = Draft().Return("Needs work");

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotInReview, result.Error);
    }

    [Fact]
    public void Return_WhenPublished_ReturnsCourseNotInReview()
    {
        var result = Published().Return("Needs work");

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotInReview, result.Error);
    }

    [Fact]
    public void Return_WhenArchived_ReturnsCourseNotInReview()
    {
        var result = Archived().Return("Needs work");

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotInReview, result.Error);
    }

    [Fact]
    public void Return_WithoutReason_ReturnsMissingReturnReason()
    {
        var course = InReview();

        var result = course.Return(" ");

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.MissingReturnReason, result.Error);
        Assert.Equal(CourseStatus.InReview, course.Status);
    }

    [Fact]
    public void Archive_WhenDraft_ReturnsCourseNotPublished()
    {
        var result = Draft().Archive(Now);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotPublished, result.Error);
    }

    [Fact]
    public void Archive_WhenInReview_ReturnsCourseNotPublished()
    {
        var result = InReview().Archive(Now);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotPublished, result.Error);
    }

    [Fact]
    public void Archive_WhenArchived_ReturnsCourseNotPublished()
    {
        var result = Archived().Archive(Now);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotPublished, result.Error);
    }

    [Fact]
    public void Restore_WhenDraft_ReturnsCourseNotArchived()
    {
        var result = Draft().Restore();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotArchived, result.Error);
    }

    [Fact]
    public void Restore_WhenInReview_ReturnsCourseNotArchived()
    {
        var result = InReview().Restore();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotArchived, result.Error);
    }

    [Fact]
    public void Restore_WhenPublished_ReturnsCourseNotArchived()
    {
        var result = Published().Restore();

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotArchived, result.Error);
    }

    // Draft-only editing

    [Fact]
    public void UpdateDetails_WhenNotDraft_ReturnsCourseNotEditable()
    {
        var result = InReview().UpdateDetails(
            "New Title", "New description", 2000, "USD", "Beginner", "English");

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotEditable, result.Error);
    }

    [Fact]
    public void AddSection_WhenNotDraft_ReturnsCourseNotEditable()
    {
        var result = Published().AddSection("New Section");

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotEditable, result.Error);
    }

    [Fact]
    public void RemoveSection_WhenNotDraft_ReturnsCourseNotEditable()
    {
        var course = InReview();

        var result = course.RemoveSection(course.Sections.First().Id);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotEditable, result.Error);
    }

    [Fact]
    public void MoveSection_WhenNotDraft_ReturnsCourseNotEditable()
    {
        var course = InReview();

        var result = course.MoveSection(course.Sections.First().Id, 1);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotEditable, result.Error);
    }

    [Fact]
    public void AddLesson_WhenNotDraft_ReturnsCourseNotEditable()
    {
        var course = InReview();
        var sectionId = course.Sections.First().Id;

        var result = course.AddLesson(sectionId, "New Lesson", "Video", "link", 5, false);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotEditable, result.Error);
    }

    [Fact]
    public void RemoveLesson_WhenNotDraft_ReturnsCourseNotEditable()
    {
        var course = InReview();
        var section = course.Sections.First();

        var result = course.RemoveLesson(section.Id, section.Lessons.First().Id);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotEditable, result.Error);
    }

    [Fact]
    public void MoveLesson_WhenNotDraft_ReturnsCourseNotEditable()
    {
        var course = InReview();
        var section = course.Sections.First();

        var result = course.MoveLesson(section.Id, section.Lessons.First().Id, 1);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotEditable, result.Error);
    }

    // Positioning (unchanged behaviour)

    [Fact]
    public void AddSection_AssignsSequentialPositions()
    {
        var course = Draft();

        course.AddSection("Second");
        course.AddSection("Third");

        Assert.Equal(
            ["Section 1", "Second", "Third"],
            course.Sections.Select(section => section.Title));
        Assert.Equal([1, 2, 3], course.Sections.Select(section => section.Position));
    }

    [Fact]
    public void AddSection_AtRequestedPosition_ReordersSections()
    {
        var course = Draft();
        course.AddSection("Second");

        course.AddSection("Inserted", position: 2);

        Assert.Equal(
            ["Section 1", "Inserted", "Second"],
            course.Sections.Select(section => section.Title));
        Assert.Equal([1, 2, 3], course.Sections.Select(section => section.Position));
    }

    [Fact]
    public void RemoveSection_RenumbersRemainingSections()
    {
        var course = Draft();
        var firstId = course.Sections.First().Id;
        course.AddSection("Second");
        course.AddSection("Third");

        var result = course.RemoveSection(firstId);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            ["Second", "Third"],
            course.Sections.Select(section => section.Title));
        Assert.Equal([1, 2], course.Sections.Select(section => section.Position));
    }

    [Fact]
    public void MoveSection_ReordersSections()
    {
        var course = Draft();
        course.AddSection("Second");

        var result = course.MoveSection(course.Sections.First().Id, 2);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            ["Second", "Section 1"],
            course.Sections.Select(section => section.Title));
        Assert.Equal([1, 2], course.Sections.Select(section => section.Position));
    }

    [Fact]
    public void AddLesson_AssignsSequentialPositions()
    {
        var course = Draft();
        var sectionId = course.Sections.First().Id;

        course.AddLesson(sectionId, "Second", "Video", "link-2", 5, false);

        var lessons = course.FindSection(sectionId)!.Lessons;

        Assert.Equal(["Lesson 1", "Second"], lessons.Select(lesson => lesson.Title));
        Assert.Equal([1, 2], lessons.Select(lesson => lesson.Position));
    }

    [Fact]
    public void RemoveLesson_RenumbersRemainingLessons()
    {
        var course = Draft();
        var sectionId = course.Sections.First().Id;
        var secondId = course.AddLesson(sectionId, "Second", "Video", "link-2", 5, false).Value;

        var result = course.RemoveLesson(sectionId, secondId);

        var lessons = course.FindSection(sectionId)!.Lessons;

        Assert.True(result.IsSuccess);
        Assert.Equal(["Lesson 1"], lessons.Select(lesson => lesson.Title));
        Assert.Equal([1], lessons.Select(lesson => lesson.Position));
    }

    [Fact]
    public void MoveLesson_ReordersLessons()
    {
        var course = Draft();
        var sectionId = course.Sections.First().Id;
        var secondId = course.AddLesson(sectionId, "Second", "Video", "link-2", 5, false).Value;

        var result = course.MoveLesson(sectionId, secondId, 1);

        var lessons = course.FindSection(sectionId)!.Lessons;

        Assert.True(result.IsSuccess);
        Assert.Equal(["Second", "Lesson 1"], lessons.Select(lesson => lesson.Title));
        Assert.Equal([1, 2], lessons.Select(lesson => lesson.Position));
    }
}
