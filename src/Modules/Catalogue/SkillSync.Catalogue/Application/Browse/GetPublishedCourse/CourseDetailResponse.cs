namespace SkillSync.Catalogue.Application.Browse.GetPublishedCourse;

internal sealed record CourseDetailResponse(
    Guid Id,
    Guid InstructorId,
    string Title,
    string? ShortDescription,
    string Level,
    string Language,
    long Price,
    string Currency,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? PublishedAtUtc,
    IReadOnlyCollection<CourseSectionResponse> Sections,
    string? ReturnedReason);
