using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Sections;

internal sealed record RemoveSectionCommand(
    Guid CourseId,
    Guid InstructorId,
    Guid SectionId) : ICommand;

internal sealed class RemoveSectionHandler(
    ICourseRepository courseRepository)
    : ICommandHandler<RemoveSectionCommand>
{
    public async Task<Result> Handle(
        RemoveSectionCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure(CatalogueErrors.CourseNotFound);

        if (!course.IsOwnedBy(command.InstructorId))
            return Result.Failure(CatalogueErrors.NotCourseOwner);

        var result = course.RemoveSection(command.SectionId);

        if (result.IsFailure)
            return result;

        await courseRepository.SaveChangesAsync(course, cancellationToken);

        return Result.Success();
    }
}
