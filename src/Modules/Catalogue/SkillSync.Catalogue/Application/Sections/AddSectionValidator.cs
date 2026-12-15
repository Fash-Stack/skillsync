using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Sections;

internal sealed class AddSectionValidator : ICommandValidator<AddSectionCommand>
{
    public Result Validate(AddSectionCommand command)
    {
        if (command.CourseId == Guid.Empty || command.InstructorId == Guid.Empty)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidIdentifiers",
                "A course id and instructor id are required."));
        }

        if (string.IsNullOrWhiteSpace(command.Title) || command.Title.Length > 200)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidSectionTitle",
                "A section title between 1 and 200 characters is required."));
        }

        if (command.Position is < 1)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidPosition",
                "The position must be at least 1."));
        }

        return Result.Success();
    }
}
