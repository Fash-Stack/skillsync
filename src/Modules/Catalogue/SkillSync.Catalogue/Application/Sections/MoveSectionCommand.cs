using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Sections;

internal sealed record MoveSectionCommand(
    Guid CourseId,
    Guid InstructorId,
    Guid SectionId,
    int NewPosition) : ICommand;

internal sealed class MoveSectionHandler(
    ICourseRepository courseRepository)
    : ICommandHandler<MoveSectionCommand>
{
    public async Task<Result> Handle(
        MoveSectionCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure(CatalogueErrors.CourseNotFound);

        if (!course.IsOwnedBy(command.InstructorId))
            return Result.Failure(CatalogueErrors.NotCourseOwner);

        var result = course.MoveSection(command.SectionId, command.NewPosition);

        if (result.IsFailure)
            return result;

        await courseRepository.SaveChangesAsync(course, cancellationToken);

        return Result.Success();
    }
}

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
