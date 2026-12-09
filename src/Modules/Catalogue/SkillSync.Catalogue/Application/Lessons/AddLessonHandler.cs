using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Lessons;

internal sealed class AddLessonHandler(
    ICourseRepository courseRepository)
    : ICommandHandler<AddLessonCommand, AddLessonResponse>
{
    public async Task<Result<AddLessonResponse>> Handle(
        AddLessonCommand command,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(command.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure<AddLessonResponse>(CatalogueErrors.CourseNotFound);

        if (!course.IsOwnedBy(command.InstructorId))
            return Result.Failure<AddLessonResponse>(CatalogueErrors.NotCourseOwner);

        var result = course.AddLesson(
            command.SectionId,
            command.Title,
            command.Type,
            command.ContentLink,
            command.DurationMinutes,
            command.FreePreview,
            command.Position);

        if (result.IsFailure)
            return Result.Failure<AddLessonResponse>(result.Error);

        var saveResult = await courseRepository.SaveChangesAsync(course, cancellationToken);

        if (saveResult.IsFailure)
            return Result.Failure<AddLessonResponse>(saveResult.Error);

        return Result.Success(new AddLessonResponse(result.Value));
    }
}
