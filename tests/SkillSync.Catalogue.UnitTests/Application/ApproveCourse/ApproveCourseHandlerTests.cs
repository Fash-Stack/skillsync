using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.ApproveCourse;
using SkillSync.Catalogue.Domain;

namespace SkillSync.Catalogue.UnitTests.Application.ApproveCourse;

public class ApproveCourseHandlerTests
{
    private readonly ICourseRepository _repository = Substitute.For<ICourseRepository>();

    [Fact]
    public async Task Handle_WhenCourseDoesNotExist_ReturnsCourseNotFound()
    {
        _repository
            .GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((Course?)null);

        var result = await CreateHandler().Handle(
            new ApproveCourseCommand(Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotFound, result.Error);
    }

    [Fact]
    public async Task Handle_WhenCourseIsNotInReview_ReturnsCourseNotInReview()
    {
        var course = CourseTestData.CreateDraft(Guid.NewGuid());

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new ApproveCourseCommand(course.Id),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.CourseNotInReview, result.Error);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenInReview_ApprovesAndPersists()
    {
        var course = CourseTestData.CreateInReview(Guid.NewGuid());

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            new ApproveCourseCommand(course.Id),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(CourseStatus.Published, course.Status);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    private ApproveCourseHandler CreateHandler() => new(_repository);
}
