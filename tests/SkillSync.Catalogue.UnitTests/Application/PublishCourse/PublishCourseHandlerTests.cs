using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.PublishCourse;
using SkillSync.Catalogue.Domain;

namespace SkillSync.Catalogue.UnitTests.Application.PublishCourse;

public class PublishCourseHandlerTests
{
    private readonly ICourseRepository _repository = Substitute.For<ICourseRepository>();

    [Fact]
    public async Task Handle_WhenCourseDoesNotExist_ReturnsCourseNotFound()
    {
        _repository
            .GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((Course?)null);

        var result = await CreateHandler().Handle(
            new PublishCourseCommand(Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotFound, result.Error);
    }

    [Fact]
    public async Task Handle_WhenUserIsNotOwner_ReturnsNotCourseOwner()
    {
        var course = CourseTestData.CreatePublishable(Guid.NewGuid());

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new PublishCourseCommand(course.Id, Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.NotCourseOwner, result.Error);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenPublishRulesFail_DoesNotPersist()
    {
        var instructorId = Guid.NewGuid();
        var course = CourseTestData.CreateDraft(instructorId);

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new PublishCourseCommand(course.Id, instructorId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.MissingDescription, result.Error);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenValid_PublishesAndPersists()
    {
        var instructorId = Guid.NewGuid();
        var course = CourseTestData.CreatePublishable(instructorId);

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new PublishCourseCommand(course.Id, instructorId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(CourseStatus.Published, course.Status);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    private PublishCourseHandler CreateHandler() => new(_repository);
}
