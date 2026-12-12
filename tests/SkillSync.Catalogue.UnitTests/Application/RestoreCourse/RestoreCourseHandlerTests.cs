using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.RestoreCourse;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Application.RestoreCourse;

public class RestoreCourseHandlerTests
{
    private readonly ICourseRepository _repository = Substitute.For<ICourseRepository>();

    public RestoreCourseHandlerTests()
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
            new RestoreCourseCommand(Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotFound, result.Error);
    }

    [Fact]
    public async Task Handle_WhenUserIsNotOwner_ReturnsNotCourseOwner()
    {
        var course = CourseTestData.CreateArchived(Guid.NewGuid());

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new RestoreCourseCommand(course.Id, Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.NotCourseOwner, result.Error);
    }

    [Fact]
    public async Task Handle_WhenCourseIsNotArchived_ReturnsCourseNotArchived()
    {
        var instructorId = Guid.NewGuid();
        var course = CourseTestData.CreateDraft(instructorId);

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new RestoreCourseCommand(course.Id, instructorId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotArchived, result.Error);
    }

    [Fact]
    public async Task Handle_WhenArchived_RestoresAndPersists()
    {
        var instructorId = Guid.NewGuid();
        var course = CourseTestData.CreateArchived(instructorId);

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new RestoreCourseCommand(course.Id, instructorId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(CourseStatus.Draft, course.Status);
        Assert.True(course.HasEverBeenPublished);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    private RestoreCourseHandler CreateHandler() => new(_repository);
}
