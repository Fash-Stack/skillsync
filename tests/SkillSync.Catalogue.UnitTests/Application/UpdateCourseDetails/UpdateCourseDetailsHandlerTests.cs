using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.UpdateCourseDetails;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Application.UpdateCourseDetails;

public class UpdateCourseDetailsHandlerTests
{
    private readonly ICourseRepository _repository = Substitute.For<ICourseRepository>();

    public UpdateCourseDetailsHandlerTests()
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
            CreateCommand(Guid.NewGuid(), Guid.NewGuid()),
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
            CreateCommand(course.Id, Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CatalogueErrors.NotCourseOwner, result.Error);

        await _repository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenOwner_UpdatesAndPersists()
    {
        var instructorId = Guid.NewGuid();
        var course = CourseTestData.CreateDraft(instructorId);

        _repository
            .GetAsync(course.Id, Arg.Any<CancellationToken>())
            .Returns(course);

        var result = await CreateHandler().Handle(
            CreateCommand(course.Id, instructorId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Updated Title", course.Title);
        Assert.Equal("Updated description", course.ShortDescription);

        await _repository.Received(1)
            .SaveChangesAsync(course, Arg.Any<CancellationToken>());
    }

    private UpdateCourseDetailsHandler CreateHandler() => new(_repository);

    private static UpdateCourseDetailsCommand CreateCommand(Guid courseId, Guid instructorId) =>
        new(
            courseId,
            instructorId,
            "Updated Title",
            "Updated description",
            2000,
            "EUR",
            "Advanced",
            "French");
}
