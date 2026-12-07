using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Sections;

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
