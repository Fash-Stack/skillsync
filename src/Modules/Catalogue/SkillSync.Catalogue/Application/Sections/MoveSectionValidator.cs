using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Sections;

internal sealed class MoveSectionValidator : ICommandValidator<MoveSectionCommand>
{
    public Result Validate(MoveSectionCommand command)
    {
        if (command.CourseId == Guid.Empty ||
            command.InstructorId == Guid.Empty ||
            command.SectionId == Guid.Empty)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidIdentifiers",
                "A course id, instructor id, and section id are required."));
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
