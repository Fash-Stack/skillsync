using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Browse.GetPublishedCourse;

internal sealed class GetPublishedCourseHandler(
    ICourseRepository courseRepository)
    : IQueryHandler<GetPublishedCourseQuery, CourseDetailResponse>
{
    public async Task<Result<CourseDetailResponse>> Handle(
        GetPublishedCourseQuery query,
        CancellationToken cancellationToken)
    {
        var course = await courseRepository.GetAsync(query.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure<CourseDetailResponse>(CatalogueErrors.CourseNotFound);

        if (course.Status != CourseStatus.Published && !CanViewUnpublished(course, query))
            return Result.Failure<CourseDetailResponse>(CatalogueErrors.CourseNotFound);

        var includeReturnedReason =
            query.ViewerId is { } viewerId && course.IsOwnedBy(viewerId);

        var includeVideoFields =
            includeReturnedReason || query.ViewerIsAdmin;

        return Result.Success(Map(course, includeReturnedReason, includeVideoFields));
    }

    private static bool CanViewUnpublished(Course course, GetPublishedCourseQuery query)
    {
        if (query.ViewerIsAdmin)
            return true;

        return query.ViewerId is { } viewerId && course.IsOwnedBy(viewerId);
    }

    private static CourseDetailResponse Map(
        Course course,
        bool includeReturnedReason,
        bool includeVideoFields) =>
        new(
            course.Id,
            course.InstructorId,
            course.Title,
            course.ShortDescription,
            course.Level,
            course.Language,
            course.Price,
            course.Currency,
            course.Status.ToString(),
            course.CreatedAtUtc,
            course.PublishedAtUtc,
            course.Sections
                .OrderBy(section => section.Position)
                .Select(section => new CourseSectionResponse(
                    section.Id,
                    section.Title,
                    section.Position,
                    section.Lessons
                        .OrderBy(lesson => lesson.Position)
                        .Select(lesson => new CourseLessonResponse(
                            lesson.Id,
                            lesson.Title,
                            lesson.Type,
                            lesson.ContentLink,
                            lesson.DurationMinutes,
                            lesson.FreePreview,
                            lesson.Position,
                            VideoStatusOf(lesson, includeVideoFields),
                            includeVideoFields && lesson.Type == LessonTypes.Video
                                ? lesson.VideoLengthSeconds
                                : null,
                            includeVideoFields &&
                            lesson.Type == LessonTypes.Video &&
                            lesson.VideoStatus == VideoStatus.Failed
                                ? "Video processing failed."
                                : null))
                        .ToList()))
                .ToList(),
            includeReturnedReason ? course.ReturnedReason : null);

    private static string? VideoStatusOf(Lesson lesson, bool includeVideoFields) =>
        !includeVideoFields || lesson.Type != LessonTypes.Video
            ? null
            : lesson.VideoStatus.ToString();
}
