using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.DeleteCourse;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Application.DeleteCourse;

public class DeleteCourseHandlerTests
{
    private readonly ICourseRepository _repository = Substitute.For<ICourseRepository>();
    private readonly IVideoService _videoService = Substitute.For<IVideoService>();

    public DeleteCourseHandlerTests()
    {
        _repository
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        _videoService
            .DeleteVideoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
    }

    [Fact]
    public async Task Handle_WhenCourseDoesNotExist_ReturnsCourseNotFound()
    {
        _repository
            .GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((Course?)null);

        var result = await CreateHandler().Handle(
            new DeleteCourseCommand(Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotFound, result.Error);
    }

    [Fact]
    public async Task Handle_WhenUserIsNotOwner_ReturnsNotCourseOwner()
    {
        var course = CourseTestData.CreateDraft(Guid.NewGuid());

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new DeleteCourseCommand(course.Id, Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.NotCourseOwner, result.Error);

        _repository.DidNotReceive().Remove(Arg.Any<Course>());
    }

    [Fact]
    public async Task Handle_WhenCourseIsNotDraft_ReturnsCourseNotDeletable()
    {
        var instructorId = Guid.NewGuid();
        var course = CourseTestData.CreatePublished(instructorId);

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new DeleteCourseCommand(course.Id, instructorId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotDeletable, result.Error);

        _repository.DidNotReceive().Remove(Arg.Any<Course>());
    }

    [Fact]
    public async Task Handle_WhenDraftWasNeverPublished_RemovesAndPersists()
    {
        var instructorId = Guid.NewGuid();
        var course = CourseTestData.CreateDraft(instructorId);

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new DeleteCourseCommand(course.Id, instructorId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        _repository.Received(1).Remove(course);
        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenDraftWasPublishedBefore_ReturnsCourseNotDeletable()
    {
        var instructorId = Guid.NewGuid();
        var course = CourseTestData.CreatePublished(instructorId);
        Assert.True(course.Archive(CourseTestData.Now).IsSuccess);
        Assert.True(course.Restore().IsSuccess);
        Assert.Equal(CourseStatus.Draft, course.Status);

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new DeleteCourseCommand(course.Id, instructorId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotDeletable, result.Error);

        _repository.DidNotReceive().Remove(Arg.Any<Course>());
    }

    private DeleteCourseHandler CreateHandler() => new(_repository, _videoService);
}
