using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Sections;

internal sealed record AddSectionCommand(
    Guid CourseId,
    Guid InstructorId,
    string Title,
    int? Position) : ICommand<AddSectionResponse>;

internal sealed record AddSectionResponse(Guid SectionId);

internal sealed class AddSectionHandler(
    ICourseRepository courseRepository)
    : ICommandHandler<AddSectionCommand, AddSectionResponse>
{
    public async Task<Result<AddSectionResponse>> Handle(
        AddSectionCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure<AddSectionResponse>(CatalogueErrors.CourseNotFound);

        if (!course.IsOwnedBy(command.InstructorId))
            return Result.Failure<AddSectionResponse>(CatalogueErrors.NotCourseOwner);

        var result = course.AddSection(command.Title, command.Position);

        if (result.IsFailure)
            return Result.Failure<AddSectionResponse>(result.Error);

        await courseRepository.SaveChangesAsync(course, cancellationToken);

        return Result.Success(new AddSectionResponse(result.Value));
    }
}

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
