namespace SkillSync.Catalogue.Application.Browse.GetPublishedCourse;

internal sealed record CourseSectionResponse(
    Guid Id,
    string Title,
    int Position,
    IReadOnlyCollection<CourseLessonResponse> Lessons);
