using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.DeleteCourse;

internal sealed class DeleteCourseHandler(
    ICourseRepository courseRepository,
    IVideoService videoService)
    : ICommandHandler<DeleteCourseCommand>
{
    public async Task<Result> Handle(
        DeleteCourseCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure(CatalogueErrors.CourseNotFound);

        if (!course.IsOwnedBy(command.InstructorId))
            return Result.Failure(CatalogueErrors.NotCourseOwner);

        if (course.Status != CourseStatus.Draft || course.HasEverBeenPublished)
            return Result.Failure(CatalogueErrors.CourseNotDeletable);

        var assetIds = course.Sections
            .SelectMany(section => section.Lessons)
            .Select(lesson => lesson.VideoAssetId)
            .OfType<string>()
            .Where(assetId => !string.IsNullOrWhiteSpace(assetId))
            .Distinct()
            .ToList();

        courseRepository.Remove(course);

        var saveResult = await courseRepository.SaveChangesAsync(course, cancellationToken);

        if (saveResult.IsFailure)
            return saveResult;

        foreach (var assetId in assetIds)
            await videoService.DeleteVideoAsync(assetId, cancellationToken);

        return Result.Success();
    }
}
