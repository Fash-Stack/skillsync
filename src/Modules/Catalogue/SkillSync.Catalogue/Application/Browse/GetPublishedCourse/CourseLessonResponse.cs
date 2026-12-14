namespace SkillSync.Catalogue.Application.Browse.GetPublishedCourse;

// VideoStatus/DurationSeconds/FailureReason are owner/Admin-only fields.
// The handler fills them only for the course owner or an admin; everyone
// else (and non-video lessons) gets nulls. Never add asset/upload/playback
// ids here.
internal sealed record CourseLessonResponse(
    Guid Id,
    string Title,
    string Type,
    string ContentLink,
    int DurationMinutes,
    bool FreePreview,
    int Position,
    string? VideoStatus,
    int? DurationSeconds,
    string? FailureReason);
