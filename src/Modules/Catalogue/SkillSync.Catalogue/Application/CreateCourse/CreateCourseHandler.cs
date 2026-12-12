using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.CreateCourse;

internal sealed class CreateCourseHandler(
    ICourseRepository courseRepository)
    : ICommandHandler<CreateCourseCommand, CreateCourseResponse>
{
    public async Task<Result<CreateCourseResponse>> Handle(
        CreateCourseCommand command,
        CancellationToken cancellationToken)
    {
        var course = Course.Create(
            command.InstructorId,
            command.Title,
            command.Price,
            command.Currency,
            command.Level,
            command.Language,
            DateTimeOffset.UtcNow);

        courseRepository.Add(course);

        var saveResult = await courseRepository.SaveChangesAsync(course, cancellationToken);

        if (saveResult.IsFailure)
            return Result.Failure<CreateCourseResponse>(saveResult.Error);

        return Result.Success(new CreateCourseResponse(course.Id));
    }
}
