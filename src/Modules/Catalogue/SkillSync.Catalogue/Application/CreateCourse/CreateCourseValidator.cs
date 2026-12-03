using System.Text.RegularExpressions;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.CreateCourse;

internal sealed partial class CreateCourseValidator : ICommandValidator<CreateCourseCommand>
{
    [GeneratedRegex("^[A-Za-z]{3}$")]
    private static partial Regex CurrencyRegex();

    public Result Validate(CreateCourseCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Title) || command.Title.Length > 200)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidTitle",
                "A course title between 1 and 200 characters is required."));
        }

        if (command.Price < 0)
        {
            return Result.Failure(DomainError.Validation(
                "Catalogue.InvalidPrice",
                "The price must not be negative."));
        }

        if (!CurrencyRegex().IsMatch(command.Currency))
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
