using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Lessons;

internal sealed class AddLessonValidator : ICommandValidator<AddLessonCommand>
{
    public Result Validate(AddLessonCommand command)
    {
        if (command.CourseId == Guid.Empty ||
            command.InstructorId == Guid.Empty ||
            command.SectionId == Guid.Empty)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidIdentifiers",
                "A course id, instructor id, and section id are required."));
        }

        if (string.IsNullOrWhiteSpace(command.Title) || command.Title.Length > 200)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidLessonTitle",
                "A lesson title between 1 and 200 characters is required."));
        }

        if (string.IsNullOrWhiteSpace(command.Type) || command.Type.Length > 32)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidLessonType",
                "A lesson type of at most 32 characters is required."));
        }

        if (string.IsNullOrWhiteSpace(command.ContentLink) || command.ContentLink.Length > 512)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidContentLink",
                "A content link of at most 512 characters is required."));
        }

        if (command.DurationMinutes < 0)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidDuration",
                "The duration must not be negative."));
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
