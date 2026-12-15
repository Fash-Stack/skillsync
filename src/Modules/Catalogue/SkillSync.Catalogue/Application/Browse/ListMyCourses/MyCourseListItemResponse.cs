namespace SkillSync.Catalogue.Application.Browse.ListMyCourses;

internal sealed record MyCourseListItemResponse(
    Guid Id,
    Guid InstructorId,
    string Title,
    string? ShortDescription,
    string Level,
    string Language,
    long Price,
    string Currency,
    string Status,
    DateTimeOffset? PublishedAtUtc,
    string? ReturnedReason);
