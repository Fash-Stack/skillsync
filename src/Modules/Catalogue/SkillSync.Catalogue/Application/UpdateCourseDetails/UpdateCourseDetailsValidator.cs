using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.UpdateCourseDetails;

internal sealed class UpdateCourseDetailsValidator : ICommandValidator<UpdateCourseDetailsCommand>
{
    public Result Validate(UpdateCourseDetailsCommand command)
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
                "Catalogue.InvalidTitle",
                "A course title between 1 and 200 characters is required."));
        }

        if (command.ShortDescription is { Length: > 500 })
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidDescription",
                "The short description must not exceed 500 characters."));
        }

        if (command.Price < 0)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidPrice",
                "The price must not be negative."));
        }

        if (string.IsNullOrWhiteSpace(command.Currency) || command.Currency.Length != 3)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidCurrency",
                "The currency must be a three-letter ISO 4217 code."));
        }

        if (string.IsNullOrWhiteSpace(command.Level) || command.Level.Length > 32)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidLevel",
                "A course level of at most 32 characters is required."));
        }

        if (string.IsNullOrWhiteSpace(command.Language) || command.Language.Length > 32)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidLanguage",
                "A course language of at most 32 characters is required."));
        }

        return Result.Success();
    }
}
