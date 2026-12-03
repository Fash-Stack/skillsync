using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Lessons;

internal sealed record MoveLessonCommand(
    Guid CourseId,
    Guid InstructorId,
    Guid SectionId,
    Guid LessonId,
    int NewPosition) : ICommand;

internal sealed class MoveLessonHandler(
    ICourseRepository courseRepository)
    : ICommandHandler<MoveLessonCommand>
{
    public async Task<Result> Handle(
        MoveLessonCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure(CatalogueErrors.CourseNotFound);

        if (!course.IsOwnedBy(command.InstructorId))
            return Result.Failure(CatalogueErrors.NotCourseOwner);

        var result = course.MoveLesson(command.SectionId, command.LessonId, command.NewPosition);

        if (result.IsFailure)
            return result;

        await courseRepository.SaveChangesAsync(course, cancellationToken);

        return Result.Success();
    }
}

internal sealed class MoveLessonValidator : ICommandValidator<MoveLessonCommand>
{
    public Result Validate(MoveLessonCommand command)
    {
        if (command.CourseId == Guid.Empty ||
            command.InstructorId == Guid.Empty ||
            command.SectionId == Guid.Empty ||
            command.LessonId == Guid.Empty)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidIdentifiers",
                "A course id, instructor id, section id, and lesson id are required."));
        }

        if (command.NewPosition < 1)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidPosition",
                "The position must be at least 1."));
        }

        return Result.Success();
    }
}
