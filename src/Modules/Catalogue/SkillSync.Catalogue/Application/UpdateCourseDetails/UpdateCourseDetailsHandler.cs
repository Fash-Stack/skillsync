using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.UpdateCourseDetails;

internal sealed class UpdateCourseDetailsHandler(
    ICourseRepository courseRepository)
    : ICommandHandler<UpdateCourseDetailsCommand>
{
    public async Task<Result> Handle(
        UpdateCourseDetailsCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure(CatalogueErrors.CourseNotFound);

        if (!course.IsOwnedBy(command.InstructorId))
            return Result.Failure(CatalogueErrors.NotCourseOwner);

        var result = course.UpdateDetails(
            command.Title,
            command.ShortDescription,
            command.Price,
            command.Currency,
            command.Level,
            command.Language);

        if (result.IsFailure)
            return result;

        await courseRepository.SaveChangesAsync(course, cancellationToken);

        return Result.Success();
    }
}
