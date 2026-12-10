using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.Browse.GetPublishedCourse;
using SkillSync.Catalogue.Domain;

namespace SkillSync.Catalogue.UnitTests.Application.Browse.GetPublishedCourse;

public class GetPublishedCourseHandlerTests
{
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
