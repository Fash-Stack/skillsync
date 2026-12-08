namespace SkillSync.Catalogue.Application.Browse.ListPublishedCourses;

internal sealed record CourseListItemResponse(
    Guid Id,
    Guid InstructorId,
    string Title,
    string? ShortDescription,
    string Level,
    string Language,
    long Price,
    string Currency,
    string Status,
    DateTimeOffset? PublishedAtUtc);
