using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Lessons;

internal sealed record RemoveLessonCommand(
    Guid CourseId,
    Guid InstructorId,
    Guid SectionId,
    Guid LessonId) : ICommand;

internal sealed class RemoveLessonHandler(
    ICourseRepository courseRepository)
    : ICommandHandler<RemoveLessonCommand>
{
    public async Task<Result> Handle(
        RemoveLessonCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure(CatalogueErrors.CourseNotFound);

        if (!course.IsOwnedBy(command.InstructorId))
            return Result.Failure(CatalogueErrors.NotCourseOwner);

        var result = course.RemoveLesson(command.SectionId, command.LessonId);

        if (result.IsFailure)
            return result;

        await courseRepository.SaveChangesAsync(course, cancellationToken);

        return Result.Success();
    }
}
