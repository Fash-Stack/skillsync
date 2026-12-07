using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.ReturnCourse;

internal sealed class ReturnCourseHandler(
    ICourseRepository courseRepository)
    : ICommandHandler<ReturnCourseCommand>
{
    public async Task<Result> Handle(
        ReturnCourseCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure(CatalogueErrors.CourseNotFound);

        var result = course.Return(command.Reason);

        if (result.IsFailure)
            return result;

        await courseRepository.SaveChangesAsync(course, cancellationToken);

        return Result.Success();
    }
}
