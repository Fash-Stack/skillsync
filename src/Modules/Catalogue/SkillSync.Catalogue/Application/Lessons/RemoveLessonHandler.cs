using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Lessons;

internal sealed class RemoveLessonHandler(
    ICourseRepository courseRepository,
    IVideoService videoService)
    : ICommandHandler<RemoveLessonCommand>
{
    public async Task<Result> Handle(
        RemoveLessonCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure(CatalogueErrors.CourseNotFound);

        if (!course.IsOwnedBy(command.InstructorId))
            return Result.Failure(CatalogueErrors.NotCourseOwner);

        var lesson = course.FindLesson(command.LessonId);
        var assetId = lesson?.VideoAssetId ?? Guid.Empty;

        var result = course.RemoveLesson(command.SectionId, command.LessonId);

        if (result.IsFailure)
            return result;

        var saveResult = await courseRepository.SaveChangesAsync(course, cancellationToken);

        if (saveResult.IsFailure)
            return saveResult;

        if (assetId != Guid.Empty)
            await videoService.DeleteVideoAsync(assetId, cancellationToken);

        return Result.Success();
    }
}
