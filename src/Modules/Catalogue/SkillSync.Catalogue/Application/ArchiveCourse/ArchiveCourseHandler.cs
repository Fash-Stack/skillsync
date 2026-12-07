using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.ArchiveCourse;

internal sealed class ArchiveCourseHandler(
    ICourseRepository courseRepository)
    : ICommandHandler<ArchiveCourseCommand>
{
    public async Task<Result> Handle(
        ArchiveCourseCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure(CatalogueErrors.CourseNotFound);

        if (!command.ActorIsAdmin && !course.IsOwnedBy(command.ActorId))
            return Result.Failure(CatalogueErrors.NotCourseOwner);

        var result = course.Archive(DateTimeOffset.UtcNow);

        if (result.IsFailure)
            return result;

        await courseRepository.SaveChangesAsync(course, cancellationToken);

        return Result.Success();
    }
}
