using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.CreateCourse;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Application.CreateCourse;

public class CreateCourseHandlerTests
{
    private readonly ICourseRepository _repository = Substitute.For<ICourseRepository>();

    public CreateCourseHandlerTests()
    {
        _repository
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
    }

    [Fact]
    public async Task Handle_WithValidCommand_AddsCourseAndPersists()
    {
        var instructorId = Guid.NewGuid();

        var result = await new CreateCourseHandler(_repository).Handle(
            new CreateCourseCommand(
                instructorId,
                "Test Course",
                1000,
                "USD",
                "Beginner",
                "English"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        _repository.Received(1).Add(Arg.Is<Course>(course =>
            course.Id == result.Value.CourseId &&
            course.InstructorId == instructorId &&
            course.Status == CourseStatus.Draft));

        await _repository.Received(1)
            .SaveChangesAsync(Arg.Any<Course>(), Arg.Any<CancellationToken>());
    }
}
