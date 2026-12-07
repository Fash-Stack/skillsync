using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.RestoreCourse;

internal sealed class RestoreCourseHandler(
    ICourseRepository courseRepository)
    : ICommandHandler<RestoreCourseCommand>
{
    public async Task<Result> Handle(
        RestoreCourseCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure(CatalogueErrors.CourseNotFound);

        if (!course.IsOwnedBy(command.InstructorId))
            return Result.Failure(CatalogueErrors.NotCourseOwner);

        var result = course.Restore();

        if (result.IsFailure)
            return result;

        await courseRepository.SaveChangesAsync(course, cancellationToken);

        return Result.Success();
    }
}
