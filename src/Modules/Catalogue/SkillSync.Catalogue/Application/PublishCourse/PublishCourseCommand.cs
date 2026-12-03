using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.PublishCourse;

internal sealed record PublishCourseCommand(
    Guid CourseId,
    Guid InstructorId) : ICommand;

internal sealed class PublishCourseHandler(
    ICourseRepository courseRepository)
    : ICommandHandler<PublishCourseCommand>
{
    public async Task<Result> Handle(
        PublishCourseCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure(CatalogueErrors.CourseNotFound);

        if (!course.IsOwnedBy(command.InstructorId))
            return Result.Failure(CatalogueErrors.NotCourseOwner);

        var result = course.Publish(DateTimeOffset.UtcNow);

        if (result.IsFailure)
            return result;

        await courseRepository.SaveChangesAsync(course, cancellationToken);

        return Result.Success();
    }
}
