namespace SkillSync.Catalogue.Application.Browse.GetPublishedCourse;

internal sealed record CourseLessonResponse(
    Guid Id,
    string Title,
    string Type,
    string ContentLink,
    int DurationMinutes,
    bool FreePreview,
    int Position);
