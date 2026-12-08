using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Lessons;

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
