using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.UnpublishCourse;

internal sealed record UnpublishCourseCommand(
    Guid CourseId,
    Guid InstructorId) : ICommand;

internal sealed class UnpublishCourseHandler(
    ICourseRepository courseRepository)
    : ICommandHandler<UnpublishCourseCommand>
{
    public async Task<Result> Handle(
        UnpublishCourseCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure(CatalogueErrors.CourseNotFound);

        if (!course.IsOwnedBy(command.InstructorId))
            return Result.Failure(CatalogueErrors.NotCourseOwner);

        var result = course.Unpublish(DateTimeOffset.UtcNow);

        if (result.IsFailure)
            return result;

        await courseRepository.SaveChangesAsync(course, cancellationToken);

        return Result.Success();
    }
}
