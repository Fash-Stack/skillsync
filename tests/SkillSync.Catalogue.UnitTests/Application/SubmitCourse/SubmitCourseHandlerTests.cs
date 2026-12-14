using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.SubmitCourse;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Application.SubmitCourse;

public class SubmitCourseHandlerTests
{
    private readonly ICourseRepository _repository = Substitute.For<ICourseRepository>();

    public SubmitCourseHandlerTests()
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
            new SubmitCourseCommand(Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotFound, result.Error);
    }

    [Fact]
    public async Task Handle_WhenUserIsNotOwner_ReturnsNotCourseOwner()
    {
        var course = CourseTestData.CreateSubmitable(Guid.NewGuid());

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new SubmitCourseCommand(course.Id, Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.NotCourseOwner, result.Error);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenSubmitRulesFail_DoesNotPersist()
    {
        var instructorId = Guid.NewGuid();
        var course = CourseTestData.CreateDraft(instructorId);

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new SubmitCourseCommand(course.Id, instructorId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.MissingDescription, result.Error);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenValid_SubmitsAndPersists()
    {
        var instructorId = Guid.NewGuid();
        var course = CourseTestData.CreateSubmitable(instructorId);

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new SubmitCourseCommand(course.Id, instructorId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(CourseStatus.InReview, course.Status);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    private SubmitCourseHandler CreateHandler() => new(_repository);
}
